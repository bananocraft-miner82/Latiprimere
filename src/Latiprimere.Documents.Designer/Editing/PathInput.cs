using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A path in the model, chosen from the properties that fit or typed: a list to repeat over, a value that decides
/// whether something's shown, a picture, or a barcode's data.
/// </summary>
/// <param name="use">What the path is for, which says what fits.</param>
/// <param name="target">Where it's used, which says what it's relative to.</param>
/// <param name="isPlaceholder">Whether it's written as a placeholder, such as <c>{{Logo}}</c>, rather than a path
/// alone.</param>
internal sealed class PathInput(TemplatePathUse use, OutlineTarget target, bool isPlaceholder) : PropertyInput
{
	/// <summary>Gets what the path is for.</summary>
	public TemplatePathUse Use { get; } = use;

	/// <summary>Gets where it's used.</summary>
	public OutlineTarget Target { get; } = target;

	/// <summary>Gets a value indicating whether it's written as a placeholder.</summary>
	public bool IsPlaceholder { get; } = isPlaceholder;

	/// <summary>
	/// Writes a path as the property takes it.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <returns>The text.</returns>
	public string Write(string path)
	{
		return this.IsPlaceholder ? Placeholder.For(path).ToString() : path;
	}

	/// <summary>
	/// Reads the path from what the property has.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The path, or <see langword="null"/> if it has none, as a barcode's own data hasn't.</returns>
	public string? Read(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}

		if (!this.IsPlaceholder)
		{
			return text.Trim();
		}

		try
		{
			return TextRuns.ParseSingle(text, null).Placeholder?.Path;
		}
		catch (ArgumentException)
		{
			return null;
		}
	}

	/// <inheritdoc/>
	public override string? Check(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}

		if (!this.IsPlaceholder)
		{
			return PlaceholderPath.Parse(text.Trim()) is null ? DesignerStrings.FormatPathInvalid(text.Trim()) : null;
		}

		try
		{
			(string literal, Placeholder? _) = TextRuns.ParseSingle(text, null);

			// A barcode has data of its own; an image has a picture of its own, chosen as a file
			return this.Use == TemplatePathUse.Image && literal.Length > 0 ? DesignerStrings.FormatImagePlaceholderInvalid(text) : null;
		}
		catch (ArgumentException exception)
		{
			return exception.Message;
		}
	}
}
