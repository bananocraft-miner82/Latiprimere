using System;
using System.Collections.Generic;

namespace LatiprimereExamples;

/// <summary>
/// An order, which "Making documents" prints a packing slip, an invoice and a shipping label for, and "Document
/// templates" fills a template from.
/// </summary>
/// <param name="Number">The order's number.</param>
/// <param name="Date">When it was placed.</param>
/// <param name="ShipTo">Where it goes.</param>
/// <param name="Lines">What was ordered.</param>
/// <param name="Note">A note for the courier, or <see langword="null"/>.</param>
internal sealed record Order(string Number, DateTime Date, Address ShipTo, IReadOnlyList<OrderLine> Lines, string? Note);
