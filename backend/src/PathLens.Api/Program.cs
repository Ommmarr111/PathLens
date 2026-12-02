var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

// Liveness only: no checks are registered, so /healthz returns 200 while the process runs.
// Not part of the API contract; used by the Docker HEALTHCHECK (Guidelines §6.6).
builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapHealthChecks("/healthz");
app.MapControllers();

app.Run();

// Lets the integration tests use WebApplicationFactory<Program>.
public partial class Program
{
}
