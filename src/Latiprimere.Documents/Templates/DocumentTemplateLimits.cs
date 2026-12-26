namespace Latiprimere.Documents.Templates;

/// <summary>
/// The most a template file may hold when loaded, so a file from someone else can't fill memory (ADR 0079, T6). The
/// defaults suit templates with a few images; lower them for templates people upload.
/// </summary>
public sealed record DocumentTemplateLimits
{
	/// <summary>
	/// Gets the defaults: 1,000 files, 64 MiB unpacked, files expanding at most 1,000 times, JSON nested 64 deep,
	/// 100,000 elements, 256 font faces, and 1,000,000 elements in a document built from it.
	/// </summary>
	public static DocumentTemplateLimits Default { get; } = new DocumentTemplateLimits();

	/// <summary>
	/// Gets the most files the ZIP may hold.
	/// </summary>
	public int MaxEntries { get; init; } = 1_000;

	/// <summary>
	/// Gets the most bytes its files may hold, unpacked, together.
	/// </summary>
	public long MaxSize { get; init; } = 64L * 1024 * 1024;

	/// <summary>
	/// Gets the most a file larger than a mebibyte may expand when unpacked, as a multiple of its packed size: beyond
	/// it, the file is taken for a ZIP bomb.
	/// </summary>
	public int MaxCompressionRatio { get; init; } = 1_000;

	/// <summary>
	/// Gets how deep its JSON may nest.
	/// </summary>
	public int MaxJsonDepth { get; init; } = 64;

	/// <summary>
	/// Gets the most elements, runs, rows, cells and font families its document may have, together.
	/// </summary>
	public int MaxElements { get; init; } = 100_000;

	/// <summary>
	/// Gets the most font faces its families may use, together: each face of a file is read and checked on its own, so
	/// a collection whose header lists thousands of faces could otherwise be read thousands of times.
	/// </summary>
	public int MaxFontFaces { get; init; } = 256;

	/// <summary>
	/// Gets the most elements, runs, rows and cells a document built from the template may have, together, once its
	/// repetitions are filled. A template of a few elements, repeated within repetitions, could otherwise make
	/// billions: <c>Build</c> throws a <see cref="DocumentTemplateException"/> beyond it.
	/// </summary>
	public int MaxBuildElements { get; init; } = 1_000_000;
}
