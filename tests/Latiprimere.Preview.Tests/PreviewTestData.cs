using Latiprimere.Rendering;

namespace Latiprimere.Preview.Tests;

/// <summary>
/// Paper, pages and capabilities the preview's tests share.
/// </summary>
internal static class PreviewTestData
{
	/// <summary>A4, portrait.</summary>
	internal static readonly MediaSize A4 = new MediaSize { Name = "iso_a4_210x297mm", DisplayName = "A4", WidthMillimeters = 210, HeightMillimeters = 297 };

	/// <summary>US Letter, portrait.</summary>
	internal static readonly MediaSize Letter = new MediaSize { Name = "na_letter_8.5x11in", DisplayName = "Letter", WidthMillimeters = 215.9, HeightMillimeters = 279.4 };

	/// <summary>An A4 page in points.</summary>
	internal static readonly PageSize PortraitA4 = new PageSize(595.28, 841.89);

	/// <summary>The same, landscape.</summary>
	internal static readonly PageSize LandscapeA4 = new PageSize(841.89, 595.28);

	/// <summary>A small portrait page, 300 by 400 points, that sits inside A4 with white around it.</summary>
	internal static readonly PageSize SmallPortrait = new PageSize(300, 400);

	/// <summary>A printer's margins on A4: different on every side, so a turn shows.</summary>
	internal static readonly PageMargins A4Margins = new PageMargins
	{
		TopMillimeters    = 1,
		RightMillimeters  = 2,
		BottomMillimeters = 3,
		LeftMillimeters   = 4
	};

	/// <summary>
	/// Gives the options for a job on A4.
	/// </summary>
	/// <param name="orientation">The orientation.</param>
	/// <returns>The options.</returns>
	internal static PrintOptions OnA4(PageOrientation orientation = PageOrientation.PrinterDefault)
	{
		return new PrintOptions { MediaSize = PreviewTestData.A4, Orientation = orientation };
	}

	/// <summary>
	/// Gives capabilities with A4's printable area.
	/// </summary>
	/// <returns>The capabilities.</returns>
	internal static PrinterCapabilities WithA4Margins()
	{
		return new PrinterCapabilities
		{
			DefaultMediaSize = PreviewTestData.A4,
			PrintableAreas   = [new PrintableArea { Size = PreviewTestData.A4, Margins = PreviewTestData.A4Margins }]
		};
	}

	/// <summary>
	/// Gives a PDF's content, whose bytes the quadrant rasteriser ignores.
	/// </summary>
	/// <returns>The content.</returns>
	internal static PrintContent AnyPdf()
	{
		return PrintContent.FromPdf(new MemoryStream("%PDF-1.7"u8.ToArray()));
	}
}
