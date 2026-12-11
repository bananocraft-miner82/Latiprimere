using Latiprimere.Documents.Templates;

namespace LatiprimereExamples;

/// <summary>
/// Describes <see cref="Order"/>, and the types it holds, to templates. Latiprimere.Documents' source generator writes
/// the rest of the class when the project builds, and checks the project's templates against it.
/// </summary>
[DocumentModel(typeof(Order))]
internal sealed partial class OrderModels : DocumentModelContext;
