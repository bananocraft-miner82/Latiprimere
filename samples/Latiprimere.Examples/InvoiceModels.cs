using Latiprimere.Documents.Templates;

namespace LatiprimereExamples;

/// <summary>
/// Describes <see cref="Invoice"/>, and the types it holds, to templates, as <see cref="OrderModels"/> does an order.
/// </summary>
[DocumentModel(typeof(Invoice))]
internal sealed partial class InvoiceModels : DocumentModelContext;
