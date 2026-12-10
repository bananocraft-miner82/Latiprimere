namespace LatiprimereExamples;

/// <summary>
/// A line of an <see cref="Order"/>.
/// </summary>
/// <param name="Sku">The item's stock code.</param>
/// <param name="Product">What it is.</param>
/// <param name="Quantity">How many.</param>
/// <param name="UnitPrice">The price of one.</param>
internal sealed record OrderLine(string Sku, string Product, int Quantity, decimal UnitPrice);
