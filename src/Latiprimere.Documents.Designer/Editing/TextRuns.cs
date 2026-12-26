using System.Text;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A text element's runs as one string, as a template's JSON writes them: <c>{{Path:format}}</c> for a placeholder
/// and <c>{{{{</c> for a literal <c>{{</c> (ADR 0079, T3), with <c>{{$page}}</c> for the page's number and
/// <c>{{$pages}}</c> for how many there are, which a template's file writes as a run of its own (ADR 0081, VD-8 step
/// 6). Of three braces the first is a literal one, before a placeholder, as no path has one. <see cref="TypedText"/> keeps each part's style as the string is edited.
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
	/// <returns><see langword="true"/> if each page number is written plainly, with no format of its own.</returns>
	public static bool CanEdit(IReadOnlyList<TextRun> runs)
	{
		ArgumentNullException.ThrowIfNull(runs);

		return runs.All(run => run is not PageNumberRun number || TextRuns.PageText(number.Format) is not null);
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
	/// Reads runs from one string, each part with the style it had in the old runs. A placeholder with the same path and
	/// format as one the old runs had keeps its default.
	/// </summary>
	/// <param name="text">The text, with placeholders in braces.</param>
	/// <param name="old">The runs it replaces.</param>
	/// <returns>The runs.</returns>
	/// <exception cref="ArgumentException">A placeholder isn't closed, or isn't one.</exception>
	public static TextRun[] Parse(string text, IReadOnlyList<TextRun> old)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(old);

		// Said here, as what's typed on the pages may be half typed
		foreach (TextToken _ in TextRuns.Tokens(text, isStrict: true))
		{
		}

		return TypedText.Of(old).With(text.ReplaceLineEndings("\n")).ToRuns(old);
	}

	/// <summary>
	/// Finds the parts of a text that aren't printed as they're written: placeholders, page numbers and escaped braces.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="isStrict">Whether braces that aren't a placeholder are refused, rather than passed over.</param>
	/// <returns>The parts, in order.</returns>
	/// <exception cref="ArgumentException">A placeholder isn't closed, or isn't one, and that's refused.</exception>
	public static IEnumerable<TextToken> Tokens(string text, bool isStrict)
	{
		ArgumentNullException.ThrowIfNull(text);

		int at = 0;

		while (at < text.Length)
		{
			TextToken? token = TextRuns.TokenAt(text, at, isStrict);

			if (token is not null)
			{
				yield return token;
			}

			// Braces passed over are two characters, or the second would begin another
			at += token?.Length ?? (TextRuns.OpensAt(text, at) ? 2 : 1);
		}
	}

	/// <summary>
	/// Gets whether two braces at a place would start a placeholder: not the first two of three, whose first is a
	/// literal one.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="at">The place.</param>
	/// <returns>Whether they would.</returns>
	private static bool OpensAt(string text, int at)
	{
		return string.CompareOrdinal(text, at, "{{", 0, 2) == 0 && string.CompareOrdinal(text, at, "{{{", 0, 3) != 0;
	}

	/// <summary>
	/// Finds the braces that start a placeholder being typed at the end of a text.
	/// </summary>
	/// <param name="text">The text up to the caret.</param>
	/// <returns>Where they are, or <see langword="null"/> when there are none left open on its last line.</returns>
	public static int? OpenBraces(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		int at = 0;
		int? open = null;

		while (at < text.Length)
		{
			TextToken? token = TextRuns.TokenAt(text, at, isStrict: false);
			bool opens = token is null && TextRuns.OpensAt(text, at);

			open = opens ? at : token is not null || text[at] is '}' or '\n' ? null : open;
			at += token?.Length ?? (opens ? 2 : 1);
		}

		return open;
	}

	/// <summary>
	/// Reads the part at a place that isn't printed as it's written.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="at">The place.</param>
	/// <param name="isStrict">Whether braces that aren't a placeholder are refused.</param>
	/// <returns>The part, or <see langword="null"/> where there's none.</returns>
	private static TextToken? TokenAt(string text, int at, bool isStrict)
	{
		if (string.CompareOrdinal(text, at, "{{", 0, 2) != 0)
		{
			return null;
		}

		// Four braces are two written literally, so what follows them isn't a page number
		if (string.CompareOrdinal(text, at, "{{{{", 0, 4) == 0)
		{
			return new TextToken(at, 4, "{{");
		}

		if (!TextRuns.OpensAt(text, at))
		{
			return null;
		}

		if (string.CompareOrdinal(text, at, TextRuns.Page, 0, TextRuns.Page.Length) == 0)
		{
			return new TextToken(at, TextRuns.Page.Length, new PageNumberRun { Format = "{0}" });
		}

		if (string.CompareOrdinal(text, at, TextRuns.Pages, 0, TextRuns.Pages.Length) == 0)
		{
			return new TextToken(at, TextRuns.Pages.Length, new PageNumberRun { Format = "{1}" });
		}

		int close = text.IndexOf("}}", at + 2, StringComparison.Ordinal);

		if (close < 0 && !isStrict)
		{
			return null;
		}

		string written = close < 0 ? text[at..] : text[at..(close + 2)];

		try
		{
			return new TextToken(at, written.Length, TemplateText.Parse(written, null)[0]);
		}
		catch (ArgumentException) when (!isStrict)
		{
			return null;
		}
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
}
