using Microsoft.EntityFrameworkCore;

namespace Checkout.Data;

/// <summary>
/// Maps the tables created by <c>/db/demo/001_demo.sql</c>. The schema is owned by that script:
/// no EF migrations and no <c>EnsureCreated</c> (Guidelines §14).
/// </summary>
public sealed class CheckoutDbContext(DbContextOptions<CheckoutDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(product =>
        {
            product.ToTable("products");
            product.Property(p => p.Id).HasColumnName("id");
            product.Property(p => p.Name).HasColumnName("name");
            product.Property(p => p.Price).HasColumnName("price");
        });

        modelBuilder.Entity<Order>(order =>
        {
            order.ToTable("orders");
            order.Property(o => o.Id).HasColumnName("id");
            order.Property(o => o.ProductId).HasColumnName("product_id");
            order.Property(o => o.Quantity).HasColumnName("quantity");
            order.Property(o => o.UnitPrice).HasColumnName("unit_price");
            order.Property(o => o.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        });
    }
}
