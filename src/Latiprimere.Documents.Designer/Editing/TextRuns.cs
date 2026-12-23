using System.Text;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A text element's runs as one string, as a template's JSON writes them: <c>{{Path:format}}</c> for a placeholder
/// and <c>{{{{</c> for a literal <c>{{</c> (ADR 0079, T3), with <c>{{$page}}</c> for the page's number and
/// <c>{{$pages}}</c> for how many there are, which a template's file writes as a run of its own (ADR 0081, VD-8 step
/// 6). The properties panel edits text this way when every run has the same style; text styled run by run is edited on
/// the canvas, later.
/// </summary>
internal static class TextRuns
{
	/// <summary>The page's number, in text edited as one string.</summary>
	public const string Page = "{{$page}}";

	/// <summary>How many pages there are, in text edited as one string.</summary>
	public const string Pages = "{{$pages}}";

	/// <summary>
	/// Gets whether runs can be edited as one string.
	/// </summary>
	/// <param name="runs">The runs.</param>
	/// <returns><see langword="true"/> if every run has the same style, and a page number is written plainly, with no
	/// format of its own.</returns>
	public static bool CanEdit(IReadOnlyList<TextRun> runs)
	{
		ArgumentNullException.ThrowIfNull(runs);

		return runs.All(run => run is not PageNumberRun number || TextRuns.PageText(number.Format) is not null) && runs.Select(run => run.Style).Distinct().Count() <= 1;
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
			PageNumberRun number           => TextRuns.PageText(number.Format) ?? DesignerStrings.PageNumberRun,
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

		foreach (object part in TextRuns.Parts(text.ReplaceLineEndings("\n")))
		{
			if (part is PageNumberRun number)
			{
				runs.Add(number with { Style = style });
			}
			else if (part is Placeholder placeholder)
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
	/// Reads text's parts: literal text, placeholders and page numbers.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The parts, in order; one empty text for none.</returns>
	/// <exception cref="ArgumentException">A placeholder isn't closed, or isn't one.</exception>
	private static List<object> Parts(string text)
	{
		List<object> parts = new List<object>();
		int start = 0;
		int at = 0;

		while (at < text.Length)
		{
			bool isPage = string.CompareOrdinal(text, at, TextRuns.Page, 0, TextRuns.Page.Length) == 0;

			if (isPage || string.CompareOrdinal(text, at, TextRuns.Pages, 0, TextRuns.Pages.Length) == 0)
			{
				if (at > start)
				{
					parts.AddRange(TemplateText.Parse(text[start..at], null));
				}

				parts.Add(new PageNumberRun { Format = isPage ? "{0}" : "{1}" });
				at += isPage ? TextRuns.Page.Length : TextRuns.Pages.Length;
				start = at;
			}
			else
			{
				// Four braces are two written literally, so what follows them isn't a page number
				at += string.CompareOrdinal(text, at, "{{{{", 0, 4) == 0 ? 4 : 1;
			}
		}

		if (start < text.Length || parts.Count == 0)
		{
			parts.AddRange(TemplateText.Parse(text[start..], null));
		}

		return parts;
	}

	/// <summary>
	/// Writes a page number's format as text is edited: <c>Page {0} of {1}</c> as <c>Page {{$page}} of {{$pages}}</c>.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <returns>The text, or <see langword="null"/> for a format with more in it, such as <c>{0:000}</c>.</returns>
	private static string? PageText(string format)
	{
		StringBuilder text = new StringBuilder();
		StringBuilder literal = new StringBuilder();

		for (int at = 0; at < format.Length; at++)
		{
			string next = format[at..];

			if (next.StartsWith("{0}", StringComparison.Ordinal) || next.StartsWith("{1}", StringComparison.Ordinal))
			{
				text.Append(TemplateText.Escape(literal.ToString())).Append(format[at + 1] == '0' ? TextRuns.Page : TextRuns.Pages);
				literal.Clear();
				at += 2;
			}
			else if (next.StartsWith("{{", StringComparison.Ordinal) || next.StartsWith("}}", StringComparison.Ordinal))
			{
				literal.Append(format[at]);
				at++;
			}
			else if (format[at] is '{' or '}')
			{
				return null;
			}
			else
			{
				literal.Append(format[at]);
			}
		}

		return text.Append(TemplateText.Escape(literal.ToString())).ToString();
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
