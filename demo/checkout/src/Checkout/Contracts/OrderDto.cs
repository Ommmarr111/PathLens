namespace Checkout.Contracts;

public sealed record OrderDto(long OrderId, int ProductId, int Quantity, decimal UnitPrice, DateTime CreatedAt);
