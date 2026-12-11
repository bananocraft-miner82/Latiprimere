namespace Latiprimere.Documents.Commands;

/// <summary>
/// How an image is made a <see cref="MonochromeImage"/>: how its greys become dots, and the size it is scaled to.
/// </summary>
public sealed record MonochromeImageOptions
{
	/// <summary>
	/// Gets the options used when none are given: a threshold at half grey, at the image's own size.
	/// </summary>
	public static MonochromeImageOptions Default { get; } = new MonochromeImageOptions();

	/// <summary>
	/// Gets how grey pixels become black or white dots. Defaults to <see cref="MonochromeConversion.Threshold"/>.
	/// </summary>
	public MonochromeConversion Conversion { get; init; } = MonochromeConversion.Threshold;

	/// <summary>
	/// Gets the grey, 0 black to 255 white, below which a pixel is black with
	/// <see cref="MonochromeConversion.Threshold"/>. Defaults to 128, half grey.
	/// </summary>
	public byte Threshold { get; init; } = 128;

	/// <summary>
	/// Gets the width to scale the image to, in dots, or <see langword="null"/> to keep its own width, or to keep its
	/// shape when only <see cref="HeightDots"/> is given. Use the builder's <c>Dots</c> method to give it in
	/// millimetres at the printer's resolution.
	/// </summary>
	public int? WidthDots { get; init; }

	/// <summary>
	/// Gets the height to scale the image to, in dots, or <see langword="null"/> to keep its own height, or to keep
	/// its shape when only <see cref="WidthDots"/> is given.
	/// </summary>
	public int? HeightDots { get; init; }
}
