namespace LatiprimereExamples;

/// <summary>
/// A parcel sent, which a label is printed for from a template.
/// </summary>
/// <param name="TrackingNumber">The carrier's number for it.</param>
/// <param name="OrderNumber">The order in it.</param>
/// <param name="Service">The carrier's service, as large letters on the label.</param>
/// <param name="ShipFrom">Who sends it.</param>
/// <param name="ShipTo">Where it goes.</param>
/// <param name="Weight">What it weighs, in kilograms.</param>
internal sealed record Shipment(string TrackingNumber, string OrderNumber, string Service, Address ShipFrom, Address ShipTo, decimal Weight);
