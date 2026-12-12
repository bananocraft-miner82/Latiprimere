using System.Globalization;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Writes property values as the properties panel shows them, and reads them back from what's typed, in the user's
/// culture. Lengths are in millimetres unless a unit follows: <c>mm</c>, <c>cm</c>, <c>in</c> or <c>pt</c>.
/// </summary>
internal static class PropertyValues
{
	/// <summary>
	/// Writes a length, in millimetres.
	/// </summary>
	/// <param name="length">The length.</param>
	/// <returns>It as text.</returns>
	public static string FormatLength(Length length)
	{
		return Math.Round(length.Millimeters, 2).ToString("0.##", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// Reads a length.
	/// </summary>
	/// <param name="text">A number, in millimetres unless a unit follows.</param>
	/// <returns>The length.</returns>
	/// <exception cref="FormatException">The text isn't a length.</exception>
	public static Length ParseLength(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		string trimmed = text.Trim();
		Func<double, Length> unit = Length.FromMillimeters;

		foreach ((string suffix, Func<double, Length> make) in PropertyValues.Units)
		{
			if (trimmed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
			{
				trimmed = trimmed[..^suffix.Length].TrimEnd();
				unit = make;
				break;
			}
		}

		if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out double value) || !double.IsFinite(value))
		{
			throw new FormatException(DesignerStrings.FormatLengthInvalid(text));
		}

		return unit(value);
	}

	/// <summary>
	/// Writes a length that may be left out.
	/// </summary>
	/// <param name="length">The length, or <see langword="null"/>.</param>
	/// <returns>It as text, empty for none.</returns>
	public static string FormatOptionalLength(Length? length)
	{
		return length is Length value ? PropertyValues.FormatLength(value) : string.Empty;
	}

	/// <summary>
	/// Reads a length that may be left out.
	/// </summary>
	/// <param name="text">A length, or nothing.</param>
	/// <returns>The length, or <see langword="null"/> for nothing.</returns>
	/// <exception cref="FormatException">The text isn't a length.</exception>
	public static Length? ParseOptionalLength(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		return string.IsNullOrWhiteSpace(text) ? null : PropertyValues.ParseLength(text);
	}

	/// <summary>
	/// Writes edges: one length if all four are the same, otherwise left, top, right and bottom.
	/// </summary>
	/// <param name="edges">The edges.</param>
	/// <returns>They as text.</returns>
	public static string FormatEdges(Edges edges)
	{
		if (edges.Left == edges.Top && edges.Left == edges.Right && edges.Left == edges.Bottom)
		{
			return PropertyValues.FormatLength(edges.Left);
		}

		return string.Join(' ', new[] { edges.Left, edges.Top, edges.Right, edges.Bottom }.Select(PropertyValues.FormatLength));
	}

	/// <summary>
	/// Reads edges: one length for all four, two for left and right then top and bottom, or four for left, top, right
	/// and bottom, separated by spaces.
	/// </summary>
	/// <param name="text">The lengths.</param>
	/// <returns>The edges.</returns>
	/// <exception cref="FormatException">The text isn't one, two or four lengths.</exception>
	public static Edges ParseEdges(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		Length[] lengths = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(PropertyValues.ParseLength).ToArray();

		return lengths.Length switch
		{
			1 => Edges.All(lengths[0]),
			2 => Edges.Symmetric(lengths[0], lengths[1]),
			4 => new Edges(lengths[0], lengths[1], lengths[2], lengths[3]),
			_ => throw new FormatException(DesignerStrings.FormatEdgesInvalid(text)),
		};
	}

	/// <summary>
	/// Writes a colour, as <c>#RRGGBB</c>.
	/// </summary>
	/// <param name="color">The colour.</param>
	/// <returns>It as text.</returns>
	public static string FormatColor(Color color)
	{
		return color.ToHex();
	}

	/// <summary>
	/// Reads a colour, as <see cref="Color.FromHex"/> does.
	/// </summary>
	/// <param name="text">The colour, such as <c>#1F4E79</c>.</param>
	/// <returns>The colour.</returns>
	/// <exception cref="ArgumentException">The text isn't a colour.</exception>
	public static Color ParseColor(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		return Color.FromHex(text.Trim());
	}

	/// <summary>
	/// Writes a colour that may be left out.
	/// </summary>
	/// <param name="color">The colour, or <see langword="null"/>.</param>
	/// <returns>It as text, empty for none.</returns>
	public static string FormatOptionalColor(Color? color)
	{
		return color is Color value ? value.ToHex() : string.Empty;
	}

	/// <summary>
	/// Reads a colour that may be left out.
	/// </summary>
	/// <param name="text">A colour, or nothing.</param>
	/// <returns>The colour, or <see langword="null"/> for nothing.</returns>
	/// <exception cref="ArgumentException">The text isn't a colour.</exception>
	public static Color? ParseOptionalColor(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		return string.IsNullOrWhiteSpace(text) ? null : PropertyValues.ParseColor(text);
	}

	/// <summary>
	/// Writes a number.
	/// </summary>
	/// <param name="value">The number.</param>
	/// <returns>It as text.</returns>
	public static string FormatNumber(double value)
	{
		return value.ToString("0.###", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// Reads a number.
	/// </summary>
	/// <param name="text">The number.</param>
	/// <returns>The number.</returns>
	/// <exception cref="FormatException">The text isn't a finite number.</exception>
	public static double ParseNumber(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out double value) || !double.IsFinite(value))
		{
			throw new FormatException(DesignerStrings.FormatNumberInvalid(text));
		}

		return value;
	}

	/// <summary>
	/// Writes a whole number that may be left out.
	/// </summary>
	/// <param name="value">The number, or <see langword="null"/>.</param>
	/// <returns>It as text, empty for none.</returns>
	public static string FormatOptionalInteger(int? value)
	{
		return value is int number ? number.ToString(CultureInfo.CurrentCulture) : string.Empty;
	}

	/// <summary>
	/// Reads a whole number.
	/// </summary>
	/// <param name="text">The number.</param>
	/// <returns>The number.</returns>
	/// <exception cref="FormatException">The text isn't a whole number.</exception>
	public static int ParseInteger(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out int value))
		{
			throw new FormatException(DesignerStrings.FormatWholeNumberInvalid(text));
		}

		return value;
	}

	/// <summary>
	/// Reads a whole number that may be left out.
	/// </summary>
	/// <param name="text">A number, or nothing.</param>
	/// <returns>The number, or <see langword="null"/> for nothing.</returns>
	/// <exception cref="FormatException">The text isn't a whole number.</exception>
	public static int? ParseOptionalInteger(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		return string.IsNullOrWhiteSpace(text) ? null : PropertyValues.ParseInteger(text);
	}

	/// <summary>
	/// Writes text that may be left out.
	/// </summary>
	/// <param name="text">The text, or <see langword="null"/>.</param>
	/// <returns>The text, empty for none.</returns>
	public static string FormatOptionalText(string? text)
	{
		return text ?? string.Empty;
	}

	/// <summary>
	/// Reads text that may be left out.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The text trimmed, or <see langword="null"/> if it's empty.</returns>
	public static string? ParseOptionalText(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		string trimmed = text.Trim();

		return trimmed.Length == 0 ? null : trimmed;
	}

	/// <summary>
	/// Writes how wide a row's item or a table's column is: <c>2*</c> for a share of what's left, <c>auto</c> for as
	/// wide as its content, or a length.
	/// </summary>
	/// <param name="width">The width.</param>
	/// <returns>It as text.</returns>
	public static string FormatItemWidth(ItemWidth width)
	{
		return width.Sizing switch
		{
			ItemSizing.Fixed => PropertyValues.FormatLength(width.FixedWidth),
			ItemSizing.Auto  => "auto",
			_                => PropertyValues.FormatNumber(width.Share) + "*",
		};
	}

	/// <summary>
	/// Reads how wide a row's item or a table's column is.
	/// </summary>
	/// <param name="text"><c>2*</c> for a share of what's left (<c>*</c> for one share), <c>auto</c>, or a
	/// length.</param>
	/// <returns>The width.</returns>
	/// <exception cref="FormatException">The text isn't a width.</exception>
	public static ItemWidth ParseItemWidth(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		string trimmed = text.Trim();

		if (trimmed.Equals("auto", StringComparison.OrdinalIgnoreCase))
		{
			return ItemWidth.Auto();
		}

		if (trimmed.EndsWith('*'))
		{
			string share = trimmed[..^1].Trim();

			return ItemWidth.Relative(share.Length == 0 ? 1 : PropertyValues.ParseNumber(share));
		}

		return ItemWidth.Fixed(PropertyValues.ParseLength(trimmed));
	}

	/// <summary>
	/// Writes a table's columns' widths, separated by semicolons.
	/// </summary>
	/// <param name="columns">The widths.</param>
	/// <returns>They as text.</returns>
	public static string FormatItemWidths(IReadOnlyList<ItemWidth> columns)
	{
		ArgumentNullException.ThrowIfNull(columns);

		return string.Join("; ", columns.Select(PropertyValues.FormatItemWidth));
	}

	/// <summary>
	/// Reads a table's columns' widths, separated by semicolons.
	/// </summary>
	/// <param name="text">The widths.</param>
	/// <returns>The widths.</returns>
	/// <exception cref="FormatException">A width isn't one.</exception>
	public static ItemWidth[] ParseItemWidths(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		return text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(PropertyValues.ParseItemWidth).ToArray();
	}

	/// <summary>Gets the units a length may end with, longest first, and how to make a length of each.</summary>
	private static (string Suffix, Func<double, Length> Make)[] Units { get; } =
	[
		("mm", Length.FromMillimeters),
		("cm", Length.FromCentimeters),
		("in", Length.FromInches),
		("pt", Length.FromPoints),
	];
}
