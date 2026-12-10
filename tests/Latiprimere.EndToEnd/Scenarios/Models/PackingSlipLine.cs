namespace Latiprimere.EndToEnd.Scenarios.Models;

/// <summary>
/// A line of a <see cref="PackingSlip"/>.
/// </summary>
/// <param name="Item">What it is.</param>
/// <param name="Price">What it cost.</param>
public sealed record PackingSlipLine(string Item, decimal Price);
