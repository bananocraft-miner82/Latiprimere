namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// An order, a template's model in the tests.
/// </summary>
/// <param name="Number">The order's number.</param>
/// <param name="Customer">Who ordered.</param>
/// <param name="Date">When.</param>
/// <param name="Total">The total.</param>
/// <param name="IsPaid">Whether it is paid.</param>
/// <param name="Note">A note, or <see langword="null"/>.</param>
/// <param name="Lines">What was ordered.</param>
/// <param name="Logo">The shop's logo, a PNG, or <see langword="null"/>.</param>
public sealed record TestOrder(string Number, string Customer, DateTime Date, decimal Total, bool IsPaid, string? Note, IReadOnlyList<TestOrderLine> Lines, byte[]? Logo);
