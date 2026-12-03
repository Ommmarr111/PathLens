namespace Checkout.Data;

/// <summary>A row of <c>orders</c> (<c>/db/demo/001_demo.sql</c>).</summary>
public sealed class Order
{
    public long Id { get; set; }

    public int ProductId { get; set; }

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    /// <summary>Set by the database (<c>DEFAULT now()</c>), in UTC.</summary>
    public DateTime CreatedAt { get; set; }
}
