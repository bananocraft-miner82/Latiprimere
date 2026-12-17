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
	/// <param name="partAdded">Called before each part after the first is added, so a reader can count them as they
	/// are found, and stop, rather than after text of millions of placeholders has been read; or <see langword="null"/>.</param>
	/// <exception cref="ArgumentException">A placeholder isn't closed, or isn't one.</exception>
	public static List<object> Parse(string text, string? defaultValue, Action? partAdded = null)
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
					TemplateText.Add(parts, partAdded, literal.ToString());
					literal.Clear();
				}

				TemplateText.Add(parts, partAdded, colon < 0 ? Placeholder.For(inside, null, defaultValue) : Placeholder.For(inside[..colon], inside[(colon + 1)..], defaultValue));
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
			TemplateText.Add(parts, partAdded, literal.ToString());
		}

		return parts;
	}

	/// <summary>
	/// Adds a part, telling the reader first if it isn't the first.
	/// </summary>
	/// <param name="parts">The parts so far.</param>
	/// <param name="partAdded">Called for a part after the first, or <see langword="null"/>.</param>
	/// <param name="part">The part.</param>
	private static void Add(List<object> parts, Action? partAdded, object part)
	{
		if (parts.Count > 0)
		{
			partAdded?.Invoke();
		}

		parts.Add(part);
	}
}
