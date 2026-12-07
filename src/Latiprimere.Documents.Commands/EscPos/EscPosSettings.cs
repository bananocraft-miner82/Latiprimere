namespace Latiprimere.Documents.Commands;

/// <summary>
/// An <see cref="EscPosReceipt"/>'s paper, the characters that fit across it, and the code page its text is
/// encoded in.
/// </summary>
public sealed record EscPosSettings
{
	/// <summary>
	/// Gets the settings used when none are given: 80 mm paper at 203 dpi, PC437.
	/// </summary>
	public static EscPosSettings Default { get; } = new EscPosSettings();

	/// <summary>
	/// Gets the printable width in dots, which images may not exceed: 576 for 80 mm paper and 384 for 58 mm, at
	/// 203 dpi. Defaults to 576.
	/// </summary>
	public int PaperWidthDots { get; init; } = 576;

	/// <summary>
	/// Gets the characters that fit across the paper in font A at normal width: 48 on 80 mm paper, 32 on 58 mm.
	/// Defaults to 48. Columns are laid out by it.
	/// </summary>
	public int CharactersPerLine { get; init; } = 48;

	/// <summary>
	/// Gets the characters that fit across the paper in font B at normal width: 64 on 80 mm paper, 42 on 58 mm.
	/// Defaults to 64.
	/// </summary>
	public int CharactersPerLineFontB { get; init; } = 64;

	/// <summary>
	/// Gets the printer's resolution in dots per inch, which converts millimetres to dots. Defaults to 203.
	/// </summary>
	public int Dpi { get; init; } = 203;

	/// <summary>
	/// Gets the code page the text is encoded in. Defaults to <see cref="EscPosCodePage.Pc437"/>.
	/// </summary>
	public EscPosCodePage CodePage { get; init; } = EscPosCodePage.Pc437;

	/// <summary>
	/// Gets the character printed for one the code page lacks, such as <c>?</c>, or <see langword="null"/>, the
	/// default, to refuse such text with an exception.
	/// </summary>
	public char? UnknownCharacter { get; init; }
}
