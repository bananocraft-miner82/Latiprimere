namespace Latiprimere.Documents.Commands;

/// <summary>
/// How grey pixels become black or white dots when an image is made a <see cref="MonochromeImage"/>.
/// </summary>
public enum MonochromeConversion
{
	/// <summary>
	/// Each pixel black where it is darker than <see cref="MonochromeImageOptions.Threshold"/>, otherwise white: sharp
	/// edges, for logos, text and barcodes. Light greys disappear.
	/// </summary>
	Threshold = 0,

	/// <summary>
	/// An 8 × 8 ordered (Bayer) dither: greys become even patterns of dots, for photos and shading. Edges and small
	/// type come out rougher than with <see cref="Threshold"/>.
	/// </summary>
	Dither = 1,
}
