using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// Thrown when a template can't be loaded, made or filled: a file that isn't one, beyond a limit, or of a later
/// version; or placeholders that don't fit the model (ADR 0079, T4 to T6). Every problem found is in
/// <see cref="Problems"/>, so all of them can be fixed at once.
/// </summary>
public sealed class DocumentTemplateException : Exception
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentTemplateException"/> class.
	/// </summary>
	public DocumentTemplateException()
	{
		this.Problems = [];
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentTemplateException"/> class with a message.
	/// </summary>
	/// <param name="message">The message.</param>
	public DocumentTemplateException(string? message)
		: base(message)
	{
		this.Problems = [];
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentTemplateException"/> class with a message and its cause.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="innerException">The cause.</param>
	public DocumentTemplateException(string? message, Exception? innerException)
		: base(message, innerException)
	{
		this.Problems = [];
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentTemplateException"/> class with the problems found.
	/// </summary>
	/// <param name="problems">The problems, at least one.</param>
	/// <param name="innerException">The cause, or <see langword="null"/>.</param>
	/// <exception cref="ArgumentNullException"><paramref name="problems"/> is <see langword="null"/>.</exception>
	public DocumentTemplateException(IReadOnlyList<DocumentTemplateProblem> problems, Exception? innerException)
		: base(DocumentTemplateException.Describe(problems), innerException)
	{
		this.Problems = problems;
	}

	/// <summary>
	/// Gets the problems found, each with where it is.
	/// </summary>
	public IReadOnlyList<DocumentTemplateProblem> Problems { get; }

	/// <summary>
	/// Makes the exception for one problem.
	/// </summary>
	/// <param name="location">Where it is.</param>
	/// <param name="path">The path concerned, or <see langword="null"/>.</param>
	/// <param name="message">What's wrong.</param>
	/// <param name="innerException">The cause, or <see langword="null"/>.</param>
	/// <returns>The exception.</returns>
	internal static DocumentTemplateException One(string location, string? path, string message, Exception? innerException = null)
	{
		return new DocumentTemplateException([new DocumentTemplateProblem(location, path, message)], innerException);
	}

	/// <summary>
	/// Puts the problems in one message.
	/// </summary>
	private static string Describe(IReadOnlyList<DocumentTemplateProblem> problems)
	{
		ArgumentNullException.ThrowIfNull(problems);

		return problems.Count == 1
			? problems[0].ToString()
			: ExceptionMessages.FormatTemplateProblems(problems.Count, string.Join(Environment.NewLine, problems.Select(problem => "  " + problem)));
	}
}
