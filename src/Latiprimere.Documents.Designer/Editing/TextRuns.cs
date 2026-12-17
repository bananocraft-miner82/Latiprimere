using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A text element's runs as one string, as a template's JSON writes them: <c>{{Path:format}}</c> for a placeholder
/// and <c>{{{{</c> for a literal <c>{{</c> (ADR 0079, T3). The properties panel edits text this way when every run
/// has the same style and none is a page number; text styled run by run is edited on the canvas, later.
/// </summary>
internal static class TextRuns
{
	/// <summary>
	/// Gets whether runs can be edited as one string.
	/// </summary>
	/// <param name="runs">The runs.</param>
	/// <returns><see langword="true"/> if every run has the same style and none is a page number.</returns>
	public static bool CanEdit(IReadOnlyList<TextRun> runs)
	{
		ArgumentNullException.ThrowIfNull(runs);

		return runs.All(run => run is not PageNumberRun) && runs.Select(run => run.Style).Distinct().Count() <= 1;
	}

	/// <summary>
	/// Writes runs as one string.
	/// </summary>
	/// <param name="runs">The runs.</param>
	/// <returns>The text, with placeholders in braces.</returns>
	public static string Format(IReadOnlyList<TextRun> runs)
	{
		ArgumentNullException.ThrowIfNull(runs);

		return string.Concat(runs.Select(run => run switch
		{
			PlainTextRun plain             => TemplateText.Escape(plain.Text),
			PlaceholderRun placeholder     => placeholder.Placeholder.ToString(),
			PageNumberRun                  => DesignerStrings.PageNumberRun,
			_                              => string.Empty,
		}));
	}

	/// <summary>
	/// Reads runs from one string, each with the style the old runs had. A placeholder with the same path and format
	/// as one the old runs had keeps its default.
	/// </summary>
	/// <param name="text">The text, with placeholders in braces.</param>
	/// <param name="old">The runs it replaces.</param>
	/// <returns>The runs.</returns>
	/// <exception cref="ArgumentException">A placeholder isn't closed, or isn't one.</exception>
	public static TextRun[] Parse(string text, IReadOnlyList<TextRun> old)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(old);

		TextStyle? style = old.Count == 0 ? null : old[0].Style;
		List<TextRun> runs = new List<TextRun>();

		foreach (object part in TemplateText.Parse(text, null))
		{
			if (part is Placeholder placeholder)
			{
				Placeholder kept = TextRuns.Defaults(old).FirstOrDefault(existing => existing.Path == placeholder.Path && existing.Format == placeholder.Format) ?? placeholder;
				runs.Add(new PlaceholderRun { Placeholder = kept, Style = style });
			}
			else
			{
				runs.Add(new PlainTextRun { Text = (string)part, Style = style });
			}
		}

		return runs.ToArray();
	}

	/// <summary>
	/// Writes a value that is either literal or one placeholder, such as a barcode's data.
	/// </summary>
	/// <param name="literal">The literal value.</param>
	/// <param name="placeholder">The placeholder, which wins if there is one.</param>
	/// <returns>The value as text.</returns>
	public static string FormatSingle(string? literal, Placeholder? placeholder)
	{
		return placeholder is not null ? placeholder.ToString() : TemplateText.Escape(literal ?? string.Empty);
	}

	/// <summary>
	/// Reads a value that is either literal or one placeholder.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="old">The placeholder it replaces, whose default is kept if the new one matches it.</param>
	/// <returns>The literal value, or the placeholder.</returns>
	/// <exception cref="ArgumentException">The text mixes literal text and placeholders, or has more than one
	/// placeholder.</exception>
	public static (string Literal, Placeholder? Placeholder) ParseSingle(string text, Placeholder? old)
	{
		ArgumentNullException.ThrowIfNull(text);

		List<object> parts = TemplateText.Parse(text, null);

		if (parts.Count == 1 && parts[0] is Placeholder placeholder)
		{
			bool same = old is not null && old.Path == placeholder.Path && old.Format == placeholder.Format;

			return (string.Empty, same ? old : placeholder);
		}

		if (parts.Any(part => part is Placeholder))
		{
			throw new ArgumentException(DesignerStrings.FormatSinglePlaceholderOnly(text), nameof(text));
		}

		return (string.Concat(parts.Cast<string>()), null);
	}

	/// <summary>
	/// Gets the placeholders runs hold.
	/// </summary>
	/// <param name="runs">The runs.</param>
	/// <returns>Their placeholders.</returns>
	private static IEnumerable<Placeholder> Defaults(IReadOnlyList<TextRun> runs)
	{
		return runs.OfType<PlaceholderRun>().Select(run => run.Placeholder);
	}
}
