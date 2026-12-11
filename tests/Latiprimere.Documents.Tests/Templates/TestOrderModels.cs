using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// The tests' models, described by the source generator (ADR 0079, T4): <see cref="TestOrder"/>, and
/// <see cref="TestOrderLine"/>, reached through its lines.
/// </summary>
[DocumentModel(typeof(TestOrder))]
public sealed partial class TestOrderModels : DocumentModelContext;
