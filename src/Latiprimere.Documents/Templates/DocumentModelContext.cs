namespace Latiprimere.Documents.Templates;

/// <summary>
/// The model types a project's templates are filled from, described at compile time (ADR 0079, T4): derive a partial
/// class from it, with <c>[DocumentModel(typeof(Order))]</c>, and the source generator gives it a
/// <see cref="DocumentModelType{T}"/> for each type, read without reflection.
/// </summary>
public abstract class DocumentModelContext
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentModelContext"/> class.
	/// </summary>
	protected DocumentModelContext()
	{
	}
}
