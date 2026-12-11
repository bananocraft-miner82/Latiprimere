using Latiprimere.Documents.Templates;

namespace Latiprimere.EndToEnd.Scenarios.Models;

/// <summary>
/// The packing slip's models, described by Latiprimere.Documents' source generator, so a template reads them without
/// reflection, as Native AOT needs (ADR 0079, T4).
/// </summary>
[DocumentModel(typeof(PackingSlip))]
public sealed partial class PackingSlipModels : DocumentModelContext;
