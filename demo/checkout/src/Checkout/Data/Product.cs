namespace Checkout.Data;

/// <summary>A row of <c>products</c> (<c>/db/demo/001_demo.sql</c>).</summary>
public sealed class Product
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Price { get; set; }
}
