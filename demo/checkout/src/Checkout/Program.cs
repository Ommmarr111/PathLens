using System.Text.Json;
using Checkout.Contracts;
using Checkout.Data;
using Checkout.Tracing;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);

// Database at the lab IP 10.0.6.10, from ConnectionStrings__Demo (Guidelines §14, Baseline §4.5).
// MaxBatchSize(1): EF Core sends one SQL statement per command, never a batch (V20).
// The interceptor creates one DB CLIENT span per statement and adds the trace comment.
builder.Services.AddSingleton<TracingCommandInterceptor>();
builder.Services.AddDbContext<CheckoutDbContext>((services, options) =>
    options
        .UseNpgsql(
            services.GetRequiredService<IConfiguration>().GetConnectionString("Demo"),
            npgsql => npgsql.MaxBatchSize(1))
        .AddInterceptors(services.GetRequiredService<TracingCommandInterceptor>()));

// Traces (Guidelines §14): service.name = checkout, sent over OTLP to the Collector.
// The endpoint comes from the standard OTEL_EXPORTER_OTLP_ENDPOINT / OTEL_EXPORTER_OTLP_PROTOCOL variables (V9).
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("checkout"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation(options => options.Filter = context => context.Request.Path != "/health")
        .AddSource(DatabaseTracing.SourceName)
        .AddOtlpExporter());

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

var app = builder.Build();

if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Demo")))
{
    throw new InvalidOperationException(
        "ConnectionStrings:Demo is required (environment variable ConnectionStrings__Demo).");
}

app.UseExceptionHandler();

// Liveness only: no database call.
app.MapHealthChecks("/health");

// One statement: SELECT.
app.MapGet("/products", async (CheckoutDbContext db, CancellationToken ct) =>
{
    var products = await db.Products
        .AsNoTracking()
        .OrderBy(p => p.Id)
        .Select(p => new ProductDto(p.Id, p.Name, p.Price))
        .ToListAsync(ct);

    return Results.Ok(products);
});

// Two statements: SELECT the product, then INSERT the order.
app.MapPost("/checkout", async (CheckoutRequest request, CheckoutDbContext db, CancellationToken ct) =>
{
    var errors = new Dictionary<string, string[]>();
    if (request.ProductId is null)
    {
        errors["product_id"] = ["is required"];
    }

    if (request.Quantity is not > 0)
    {
        errors["quantity"] = ["must be greater than 0"];
    }

    if (errors.Count > 0)
    {
        return Results.ValidationProblem(errors);
    }

    var product = await db.Products
        .AsNoTracking()
        .Where(p => p.Id == request.ProductId)
        .Select(p => new { p.Price })
        .FirstOrDefaultAsync(ct);

    if (product is null)
    {
        return Results.Problem(title: "Unknown product", statusCode: StatusCodes.Status404NotFound);
    }

    var order = new Order
    {
        ProductId = request.ProductId!.Value,
        Quantity = request.Quantity!.Value,
        UnitPrice = product.Price,
    };
    db.Orders.Add(order);
    await db.SaveChangesAsync(ct);

    return Results.Json(
        new OrderDto(order.Id, order.ProductId, order.Quantity, order.UnitPrice, order.CreatedAt),
        statusCode: StatusCodes.Status201Created);
});

app.Run();

// Lets the tests use WebApplicationFactory<Program>.
public partial class Program
{
}
