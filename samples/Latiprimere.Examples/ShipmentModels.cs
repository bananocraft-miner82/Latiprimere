using Latiprimere.Documents.Templates;

namespace LatiprimereExamples;

/// <summary>
/// Describes <see cref="Shipment"/>, and the types it holds, to templates, as <see cref="OrderModels"/> does an order.
/// </summary>
[DocumentModel(typeof(Shipment))]
internal sealed partial class ShipmentModels : DocumentModelContext;
