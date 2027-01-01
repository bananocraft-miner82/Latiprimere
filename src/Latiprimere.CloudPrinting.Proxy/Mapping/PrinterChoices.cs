using System.Globalization;
using System.Text;

namespace Latiprimere.CloudPrinting.Proxy.Mapping;

/// <summary>
/// The names that a printer's trays, kinds of paper and output bins have in the cloud. IPP names them by keyword, which
/// people see too; but a print system's own identifiers can be numbers, as Windows's are, or have other characters.
/// Those are named after what the printer calls them, and found again by it.
/// </summary>
internal static class PrinterChoices
{
	/// <summary>
	/// Names choices.
	/// </summary>
	/// <typeparam name="T">What is chosen.</typeparam>
	/// <param name="choices">The choices.</param>
	/// <param name="read">Gets a choice's identifier and name.</param>
	/// <returns>Each choice with its keyword, all different, and always the same for the same choices.</returns>
	internal static IReadOnlyList<(string Keyword, T Choice)> Name<T>(IReadOnlyList<T> choices, Func<T, (string Id, string Name)> read)
	{
		HashSet<string> taken = new HashSet<string>(choices.Select(choice => read(choice).Id).Where(PrinterChoices.IsKeyword), StringComparer.Ordinal);
		List<(string Keyword, T Choice)> named = [];

		foreach (T choice in choices)
		{
			(string id, string name) = read(choice);

			if (PrinterChoices.IsKeyword(id))
			{
				named.Add((id, choice));

				continue;
			}

			string keyword = PrinterChoices.ToKeyword(name);

			// Two called the same are told apart by their identifiers, then by their place
			if (!taken.Add(keyword))
			{
				keyword = $"{keyword}-{PrinterChoices.ToKeyword(id)}";

				for (int number = 2; !taken.Add(keyword); number++)
				{
					keyword = string.Create(CultureInfo.InvariantCulture, $"{keyword}-{number}");
				}
			}

			named.Add((keyword, choice));
		}

		return named;
	}

	/// <summary>
	/// Finds the choice a keyword names.
	/// </summary>
	/// <typeparam name="T">What is chosen.</typeparam>
	/// <param name="choices">The choices, or <see langword="null"/> if they aren't known.</param>
	/// <param name="read">Gets a choice's identifier and name.</param>
	/// <param name="keyword">The keyword.</param>
	/// <param name="create">Makes a choice for a printer that lists none.</param>
	/// <returns>The choice, or <see langword="null"/> if the printer lists others.</returns>
	internal static T? Find<T>(IReadOnlyList<T>? choices, Func<T, (string Id, string Name)> read, string? keyword, Func<string, T> create)
		where T : class
	{
		if (string.IsNullOrEmpty(keyword))
		{
			return null;
		}

		return choices is null or { Count: 0 } ? create(keyword) : PrinterChoices.Name(choices, read).FirstOrDefault(named => named.Keyword == keyword).Choice;
	}

	/// <summary>
	/// Tells whether an identifier is a keyword that says something.
	/// </summary>
	/// <param name="id">The identifier.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsKeyword(string id)
	{
		return id.Length is > 0 and <= 255
			&& id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.')
			&& id.Any(char.IsAsciiLetter);
	}

	/// <summary>
	/// Makes a keyword of a name: lower case, without accents, and with hyphens for what else a keyword can't have.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The keyword.</returns>
	private static string ToKeyword(string name)
	{
		StringBuilder keyword = new StringBuilder();

		foreach (char character in name.Normalize(NormalizationForm.FormD))
		{
			if (char.IsAsciiLetterOrDigit(character))
			{
				keyword.Append(char.ToLowerInvariant(character));
			}
			else if (keyword.Length > 0 && keyword[^1] != '-' && CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
			{
				keyword.Append('-');
			}

			if (keyword.Length == 100)
			{
				break;
			}
		}

		string text = keyword.ToString().TrimEnd('-');

		return text.Length > 0 ? text : "other";
	}
}
