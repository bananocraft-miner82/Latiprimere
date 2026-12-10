using System.Collections.Generic;
using System.Linq;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// Reads placeholders in a template's text and their paths, as <c>TemplateText</c> and <c>PlaceholderPath</c> read
/// them when it is loaded.
/// </summary>
internal static class PlaceholderSyntax
{
	/// <summary>The path of an item's number in a repeat.</summary>
	public const string Index = "$index";

	/// <summary>What starts a path at the model.</summary>
	public const string Root = "$root.";

	/// <summary>The longest path.</summary>
	private const int MaxPathLength = 256;

	/// <summary>The longest format.</summary>
	private const int MaxFormatLength = 64;

	/// <summary>
	/// Reads text with placeholders in it.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="paths">Each placeholder's path, in order.</param>
	/// <param name="hasLiteral">Whether there is text other than placeholders.</param>
	/// <returns>What is wrong with it, or <see langword="null"/>.</returns>
	public static string? Read(string text, List<string> paths, out bool hasLiteral)
	{
		hasLiteral = false;
		int index = 0;

		while (index < text.Length)
		{
			if (string.CompareOrdinal(text, index, "{{{{", 0, 4) == 0)
			{
				hasLiteral = true;
				index += 4;
			}
			else if (string.CompareOrdinal(text, index, "{{", 0, 2) == 0)
			{
				int end = text.IndexOf("}}", index + 2, System.StringComparison.Ordinal);

				if (end < 0)
				{
					return $"A placeholder in \"{text}\" isn't closed with }}}}. To print {{{{, write {{{{{{{{.";
				}

				string inside = text.Substring(index + 2, end - index - 2);
				int colon = inside.IndexOf(':');
				string path = colon < 0 ? inside : inside.Substring(0, colon);

				if (!PlaceholderSyntax.TryParse(path, out _, out _, out _))
				{
					return PlaceholderSyntax.PathInvalid(path);
				}

				if (colon >= 0 && (inside.Length - colon - 1 is 0 or > PlaceholderSyntax.MaxFormatLength))
				{
					return $"The format \"{inside.Substring(colon + 1)}\" isn't one a placeholder can have: it must be 1 to {PlaceholderSyntax.MaxFormatLength} characters, without }}}}.";
				}

				paths.Add(path);
				index = end + 2;
			}
			else
			{
				hasLiteral = true;
				index++;
			}
		}

		return null;
	}

	/// <summary>
	/// Reads a path.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <param name="fromRoot">Whether it starts at the model.</param>
	/// <param name="isIndex">Whether it is <c>$index</c>.</param>
	/// <param name="names">Its names.</param>
	/// <returns>Whether it is a path.</returns>
	public static bool TryParse(string path, out bool fromRoot, out bool isIndex, out string[] names)
	{
		fromRoot = false;
		isIndex = path == PlaceholderSyntax.Index;
		names = System.Array.Empty<string>();

		if (path.Length == 0 || path.Length > PlaceholderSyntax.MaxPathLength)
		{
			return false;
		}

		if (isIndex)
		{
			return true;
		}

		fromRoot = path.StartsWith(PlaceholderSyntax.Root, System.StringComparison.Ordinal);
		names = (fromRoot ? path.Substring(PlaceholderSyntax.Root.Length) : path).Split('.');

		return names.All(name => name.Length > 0 && !char.IsDigit(name[0]) && name.All(character => character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_'));
	}

	/// <summary>
	/// Says a path isn't one.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <returns>The message.</returns>
	public static string PathInvalid(string path)
	{
		return $"\"{path}\" isn't a path: it must be names of letters, digits and underscores, starting with a letter or underscore, separated by dots, at most 256 characters; or $index; or $root. followed by names.";
	}
}
