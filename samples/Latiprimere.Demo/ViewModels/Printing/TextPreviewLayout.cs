using System.Text;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// Lays text out on pages as Latiprimere does where it lays text out itself (the guide's "Printing text"): Courier at
/// 10 points on a 12-point line, within half-inch margins, long lines wrapped at a space where they can, tabs every 8
/// columns, a vertical tab breaking the line, a form feed starting a page, and a Ctrl-Z at the very end left out.
/// CUPS lays text out itself, so on a CUPS queue the printout may differ.
/// </summary>
internal static class TextPreviewLayout
{
	/// <summary>The text's size, in points.</summary>
	public const double FontSizePoints = 10;

	/// <summary>The distance from one line to the next, in points.</summary>
	public const double LineHeightPoints = 12;

	/// <summary>The margin on every side, in points: half an inch.</summary>
	public const double MarginPoints = 36;

	/// <summary>The width of every Courier character, in points.</summary>
	public const double CharacterWidthPoints = 6;

	private const int TabWidth = 8;            // Columns from one tab stop to the next
	private const char Tab = '\t';
	private const char VerticalTab = '\v';
	private const char FormFeed = '\f';
	private const char EndOfFile = '\u001A';   // Ctrl-Z, which DOS-era files end with

	/// <summary>
	/// Lays text out.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="widthPoints">The paper's width, as it lies.</param>
	/// <param name="heightPoints">The paper's height, as it lies.</param>
	/// <returns>The pages, each its lines; at least one, if empty.</returns>
	public static IReadOnlyList<IReadOnlyList<string>> Layout(string text, double widthPoints, double heightPoints)
	{
		ArgumentNullException.ThrowIfNull(text);

		int columns = Math.Max(1, (int)((widthPoints - (2 * TextPreviewLayout.MarginPoints)) / TextPreviewLayout.CharacterWidthPoints));
		int rows = Math.Max(1, (int)((heightPoints - (2 * TextPreviewLayout.MarginPoints)) / TextPreviewLayout.LineHeightPoints));

		if (text.EndsWith(TextPreviewLayout.EndOfFile))
		{
			text = text[..^1];
		}

		List<IReadOnlyList<string>> pages = [];
		List<string> page = [];

		// Each line the file has, as a page break or lines that wrap to the width
		foreach (string line in text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Replace(TextPreviewLayout.VerticalTab, '\n').Split('\n'))
		{
			string[] parts = line.Split(TextPreviewLayout.FormFeed);

			for (int index = 0; index < parts.Length; index++)
			{
				if (index > 0)
				{
					pages.Add(page);
					page = [];
				}

				foreach (string wrapped in TextPreviewLayout.Wrap(TextPreviewLayout.ExpandTabs(parts[index]), columns))
				{
					if (page.Count == rows)
					{
						pages.Add(page);
						page = [];
					}

					page.Add(wrapped);
				}
			}
		}

		pages.Add(page);

		return pages;
	}

	/// <summary>
	/// Turns tabs into spaces, to the next stop every eight columns.
	/// </summary>
	/// <param name="line">The line.</param>
	/// <returns>The line without tabs.</returns>
	private static string ExpandTabs(string line)
	{
		if (!line.Contains(TextPreviewLayout.Tab, StringComparison.Ordinal))
		{
			return line;
		}

		StringBuilder expanded = new StringBuilder();

		foreach (char character in line)
		{
			if (character == TextPreviewLayout.Tab)
			{
				expanded.Append(' ', TextPreviewLayout.TabWidth - (expanded.Length % TextPreviewLayout.TabWidth));
			}
			else
			{
				expanded.Append(character);
			}
		}

		return expanded.ToString();
	}

	/// <summary>
	/// Wraps a line to the width, at a space where it can, else where it reaches the edge.
	/// </summary>
	/// <param name="line">The line.</param>
	/// <param name="columns">The characters a line holds.</param>
	/// <returns>The lines it takes; one, empty, for an empty line.</returns>
	private static IEnumerable<string> Wrap(string line, int columns)
	{
		if (line.Length == 0)
		{
			yield return line;

			yield break;
		}

		while (line.Length > columns)
		{
			int space = line.LastIndexOf(' ', columns);
			int cut = space > 0 ? space : columns;

			yield return line[..cut];

			line = line[cut..].TrimStart(' ');
		}

		if (line.Length > 0)
		{
			yield return line;
		}
	}
}
