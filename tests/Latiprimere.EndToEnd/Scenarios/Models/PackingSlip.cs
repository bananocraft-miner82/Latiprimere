namespace Latiprimere.EndToEnd.Scenarios.Models;

/// <summary>
/// A packing slip, the model a scenario's template is filled from (ADR 0079).
/// </summary>
/// <param name="Shop">The shop's name.</param>
/// <param name="Number">The slip's number.</param>
/// <param name="Lines">What is in the parcel.</param>
public sealed record PackingSlip(string Shop, string Number, IReadOnlyList<PackingSlipLine> Lines);
