namespace Checkout.Contracts;

/// <summary>Body of <c>POST /checkout</c>: <c>{ "product_id": …, "quantity": … }</c> (Guidelines §14).</summary>
public sealed record CheckoutRequest(int? ProductId, int? Quantity);
