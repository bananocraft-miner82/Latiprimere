using System.Globalization;
using Latiprimere.Documents.Commands.Resources;

namespace Latiprimere.Documents.Commands;

/// <summary>
/// A font a <see cref="ZplLabel"/>'s text is printed in: the printer's scalable font, one of its bitmap fonts, or a
/// font stored on it, at a size in dots.
/// </summary>
public sealed class ZplFont
{
	/// <summary>The largest height or width ZPL takes, in dots.</summary>
	private const int MaxDots = 32000;

	/// <summary>
	/// Initialises a new instance of the <see cref="ZplFont"/> class.
	/// </summary>
	/// <param name="name">The font's ZPL name: a letter or digit, or <c>@</c> for a stored font.</param>
	/// <param name="heightDots">The height, or 0 for the font's own.</param>
	/// <param name="widthDots">The width, or 0 for the font's own.</param>
	/// <param name="fileName">A stored font's file, or <see langword="null"/>.</param>
	private ZplFont(char name, int heightDots, int widthDots, string? fileName)
	{
		this.Name = name;
		this.HeightDots = heightDots;
		this.WidthDots = widthDots;
		this.FileName = fileName;
	}

	/// <summary>
	/// Gets the font's ZPL name: <c>0</c> for the scalable font, a letter or digit for a bitmap font, or <c>@</c> for
	/// a font stored on the printer.
	/// </summary>
	public char Name { get; }

	/// <summary>
	/// Gets the characters' height in dots, or 0 for the font's own.
	/// </summary>
	public int HeightDots { get; }

	/// <summary>
	/// Gets the characters' width in dots, or 0 for the font's own, or, for a scalable font, the same as its height.
	/// </summary>
	public int WidthDots { get; }

	/// <summary>
	/// Gets a stored font's file on the printer, such as <c>E:ARIAL.TTF</c>, or <see langword="null"/>.
	/// </summary>
	public string? FileName { get; }

	/// <summary>
	/// Gets the printer's scalable font (font 0, <c>^A0</c>), which most Zebra printers have, at a size.
	/// </summary>
	/// <param name="heightDots">The height in dots, 10 to 32000: about 2.5 mm, 20 dots at 203 dpi, is the smallest
	/// that reads well.</param>
	/// <param name="widthDots">The width in dots, or 0 for the same as the height.</param>
	/// <returns>The font.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A size is out of range.</exception>
	public static ZplFont Scalable(int heightDots, int widthDots = 0)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(heightDots, 10);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(heightDots, ZplFont.MaxDots);
		ArgumentOutOfRangeException.ThrowIfNegative(widthDots);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(widthDots, ZplFont.MaxDots);

		return new ZplFont('0', heightDots, widthDots == 0 ? heightDots : widthDots, fileName: null);
	}

	/// <summary>
	/// Gets one of the printer's bitmap fonts, <c>A</c> to <c>H</c> on most Zebra printers, by its name.
	/// </summary>
	/// <param name="name">The font's name: a capital letter or a digit.</param>
	/// <param name="heightDots">The height in dots, or 0 for the font's own; a bitmap font is enlarged in whole
	/// steps.</param>
	/// <param name="widthDots">The width in dots, or 0 for the font's own.</param>
	/// <returns>The font.</returns>
	/// <exception cref="ArgumentException"><paramref name="name"/> isn't a capital letter or digit.</exception>
	/// <exception cref="ArgumentOutOfRangeException">A size is out of range.</exception>
	public static ZplFont Builtin(char name, int heightDots = 0, int widthDots = 0)
	{
		if (!char.IsAsciiLetterUpper(name) && !char.IsAsciiDigit(name))
		{
			throw new ArgumentException(ExceptionMessages.FormatZplFontName(name), nameof(name));
		}

		ArgumentOutOfRangeException.ThrowIfNegative(heightDots);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(heightDots, ZplFont.MaxDots);
		ArgumentOutOfRangeException.ThrowIfNegative(widthDots);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(widthDots, ZplFont.MaxDots);

		return new ZplFont(name, heightDots, widthDots, fileName: null);
	}

	/// <summary>
	/// Gets a font stored on the printer, such as a TrueType font downloaded to it, by its file (<c>^A@</c>).
	/// </summary>
	/// <param name="fileName">The file, with its drive, such as <c>E:ARIAL.TTF</c>.</param>
	/// <param name="heightDots">The height in dots, 10 to 32000.</param>
	/// <param name="widthDots">The width in dots, or 0 for the same as the height.</param>
	/// <returns>The font.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="fileName"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="fileName"/> has no drive, or has a character ZPL can't
	/// take there.</exception>
	/// <exception cref="ArgumentOutOfRangeException">A size is out of range.</exception>
	public static ZplFont Stored(string fileName, int heightDots, int widthDots = 0)
	{
		ArgumentNullException.ThrowIfNull(fileName);

		bool hasDrive = fileName.Length > 2 && char.IsAsciiLetterUpper(fileName[0]) && fileName[1] == ':';

		if (!hasDrive || fileName.Any(character => character is < '!' or > '~' or '^' or '~' or ','))
		{
			throw new ArgumentException(ExceptionMessages.FormatZplFontFile(fileName), nameof(fileName));
		}

		ArgumentOutOfRangeException.ThrowIfLessThan(heightDots, 10);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(heightDots, ZplFont.MaxDots);
		ArgumentOutOfRangeException.ThrowIfNegative(widthDots);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(widthDots, ZplFont.MaxDots);

		return new ZplFont('@', heightDots, widthDots == 0 ? heightDots : widthDots, fileName);
	}

	/// <summary>
	/// Writes the font's <c>^A</c> command.
	/// </summary>
	/// <param name="rotation">The text's turn.</param>
	/// <returns>The command.</returns>
	internal string ToCommand(ZplRotation rotation)
	{
		char orientation = ZplLabel.ToCode(rotation);

		if (this.FileName is not null)
		{
			return string.Create(CultureInfo.InvariantCulture, $"^A@{orientation},{this.HeightDots},{this.WidthDots},{this.FileName}");
		}

		return this.HeightDots == 0 && this.WidthDots == 0
			? string.Create(CultureInfo.InvariantCulture, $"^A{this.Name}{orientation}")
			: string.Create(CultureInfo.InvariantCulture, $"^A{this.Name}{orientation},{this.HeightDots},{this.WidthDots}");
	}
}
