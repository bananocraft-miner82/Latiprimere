using Latiprimere.Ipp.Documents;
using Latiprimere.Rendering;

namespace Latiprimere.Ipp.Raster;

/// <summary>
/// Places a document's page on the paper, as Latiprimere prints it: fitted inside the paper, centred, shrunk if it is
/// larger and never enlarged, and turned a quarter when its orientation differs from the paper's. Raster jobs use it
/// (ADR 0034), and so does the preview, so the two can't differ (ADR 0074).
/// </summary>
internal static class PagePlacement
{
	/// <summary>
	/// Works out how a page sits on the paper: turned or not, and where.
	/// </summary>
	/// <param name="page">The page's size.</param>
	/// <param name="orientation">The orientation asked for, or <see cref="PageOrientation.PrinterDefault"/> to
	/// follow the page.</param>
	/// <param name="mediaWidth">The paper's width in pixels.</param>
	/// <param name="mediaHeight">The paper's height in pixels.</param>
	/// <param name="dpi">The resolution, the same across and down.</param>
	/// <returns>The rotation, and the content's place and size in pixels.</returns>
	internal static (RasterRotation Rotation, int X, int Y, int Width, int Height) Place
	(
		PageSize        page,
		PageOrientation orientation,
		int             mediaWidth,
		int             mediaHeight,
		double          dpi
	)
	{
		return PagePlacement.Place(page, orientation, mediaWidth, mediaHeight, dpi, dpi);
	}

	/// <summary>
	/// Works out how a page sits on the paper: turned or not, and where, at a resolution that may differ across and
	/// down, as PWG raster's may.
	/// </summary>
	/// <param name="page">The page's size.</param>
	/// <param name="orientation">The orientation asked for, or <see cref="PageOrientation.PrinterDefault"/> to
	/// follow the page.</param>
	/// <param name="mediaWidth">The paper's width in pixels.</param>
	/// <param name="mediaHeight">The paper's height in pixels.</param>
	/// <param name="dpiAcross">The resolution across the page.</param>
	/// <param name="dpiDown">The resolution down the page.</param>
	/// <returns>The rotation, and the content's place and size in pixels.</returns>
	internal static (RasterRotation Rotation, int X, int Y, int Width, int Height) Place
	(
		PageSize        page,
		PageOrientation orientation,
		int             mediaWidth,
		int             mediaHeight,
		double          dpiAcross,
		double          dpiDown
	)
	{
		// The paper's shape is compared in inches: in pixels, a resolution finer down than across would make it look
		// taller
		bool isLandscapePaper = mediaWidth / dpiAcross > mediaHeight / dpiDown;
		RasterRotation rotation = PagePlacement.Turn(page, orientation, isLandscapePaper);
		bool turns = rotation is RasterRotation.Clockwise90 or RasterRotation.Counterclockwise90;
		double widthPoints = turns ? page.HeightPoints : page.WidthPoints;
		double heightPoints = turns ? page.WidthPoints : page.HeightPoints;

		// The page's size at the resolution, shrunk to fit the paper, never enlarged, and centred
		double width = widthPoints / PageSize.PointsPerInch * dpiAcross;
		double height = heightPoints / PageSize.PointsPerInch * dpiDown;
		double scale = Math.Min(1.0, Math.Min(mediaWidth / width, mediaHeight / height));
		int fittedWidth = Math.Clamp((int)Math.Round(width * scale), 1, mediaWidth);
		int fittedHeight = Math.Clamp((int)Math.Round(height * scale), 1, mediaHeight);

		return
		(
			rotation,
			(mediaWidth - fittedWidth) / 2,
			(mediaHeight - fittedHeight) / 2,
			fittedWidth,
			fittedHeight
		);
	}

	/// <summary>
	/// Works out how far a page is turned on the paper. Landscape on portrait paper, or the other way round, turns the
	/// page a quarter, top to the left, and the reverse orientations turn it the other way: a quarter, top to the
	/// right, or upside down (ADR 0067).
	/// </summary>
	/// <param name="page">The page's size.</param>
	/// <param name="orientation">The orientation asked for, or <see cref="PageOrientation.PrinterDefault"/> to
	/// follow the page.</param>
	/// <param name="isLandscapePaper">Whether the paper is wider than tall.</param>
	/// <returns>The turn.</returns>
	internal static RasterRotation Turn(PageSize page, PageOrientation orientation, bool isLandscapePaper)
	{
		bool turns = PagePlacement.WantsLandscape(page, orientation) != isLandscapePaper;
		bool reversed = PageTurns.IsReverse(orientation);

		return (turns, reversed) switch
		{
			(true, false) => RasterRotation.Counterclockwise90,
			(true, true) => RasterRotation.Clockwise90,
			(false, true) => RasterRotation.Half,
			_ => RasterRotation.None,
		};
	}

	/// <summary>
	/// Works out whether a page is printed landscape: as the orientation asks, or as the page is when it asks for
	/// none.
	/// </summary>
	/// <param name="page">The page's size.</param>
	/// <param name="orientation">The orientation asked for.</param>
	/// <returns>Whether the page is landscape.</returns>
	internal static bool WantsLandscape(PageSize page, PageOrientation orientation)
	{
		return orientation switch
		{
			PageOrientation.Landscape or PageOrientation.ReverseLandscape => true,
			PageOrientation.Portrait or PageOrientation.ReversePortrait => false,
			_ => page.IsLandscape,
		};
	}
}
