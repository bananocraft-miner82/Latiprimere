using System.Text;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// Text in a template's JSON, where <c>{{Path:format}}</c> is a placeholder and <c>{{{{</c> a literal <c>{{</c>
/// (ADR 0079, T3).
/// </summary>
internal static class TemplateText
{
	/// <summary>
	/// Escapes literal text, so it reads back as it is.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>It escaped.</returns>
	public static string Escape(string text)
	{
		return text.Replace("{{", "{{{{", StringComparison.Ordinal);
	}

	/// <summary>
	/// Reads text: literal parts and placeholders, in order.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="defaultValue">The default for its placeholders, or <see langword="null"/>.</param>
	/// <returns>The parts: a string or a <see cref="Placeholder"/>.</returns>
	/// <exception cref="ArgumentException">A placeholder isn't closed, or isn't one.</exception>
	public static List<object> Parse(string text, string? defaultValue)
	{
		List<object> parts = new List<object>();
		StringBuilder literal = new StringBuilder();
		int index = 0;

		while (index < text.Length)
		{
			if (string.CompareOrdinal(text, index, "{{{{", 0, 4) == 0)
			{
				literal.Append("{{");
				index += 4;
			}
			else if (string.CompareOrdinal(text, index, "{{", 0, 2) == 0)
			{
				int end = text.IndexOf("}}", index + 2, StringComparison.Ordinal);

				if (end < 0)
				{
					throw new ArgumentException(ExceptionMessages.FormatTemplateTextUnclosed(text), nameof(text));
				}

				string inside = text[(index + 2)..end];
				int colon = inside.IndexOf(':', StringComparison.Ordinal);

				if (literal.Length > 0)
				{
					parts.Add(literal.ToString());
					literal.Clear();
				}

				parts.Add(colon < 0 ? Placeholder.For(inside, null, defaultValue) : Placeholder.For(inside[..colon], inside[(colon + 1)..], defaultValue));
				index = end + 2;
			}
			else
			{
				literal.Append(text[index]);
				index++;
			}
		}

		if (literal.Length > 0 || parts.Count == 0)
		{
			parts.Add(literal.ToString());
		}

		return parts;
	}
}
