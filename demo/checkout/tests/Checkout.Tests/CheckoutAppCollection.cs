namespace Checkout.Tests;

/// <summary>
/// The app tests share one PostgreSQL container and run one after another,
/// so the tracing tests see only the spans of their own requests.
/// </summary>
[CollectionDefinition(Name)]
public sealed class CheckoutAppCollection : ICollectionFixture<CheckoutAppFixture>
{
    public const string Name = "Checkout app";
}
