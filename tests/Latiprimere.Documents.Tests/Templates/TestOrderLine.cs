namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// An order's line, in the tests.
/// </summary>
/// <param name="Product">What.</param>
/// <param name="Quantity">How many.</param>
/// <param name="Price">The price of one.</param>
public sealed record TestOrderLine(string Product, int Quantity, decimal Price);
