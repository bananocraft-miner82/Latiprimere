using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Pages;

/// <summary>
/// A page in the dialog: its JPEG as scanned, where it is among the others, and what the user has done to it.
/// </summary>
internal sealed partial class PageItem : ObservableObject
{
	/// <summary>
	/// The most pixels a page in several scans may have to be shown: A4 or Legal at 600 dpi. Decoding one takes 6 bytes a
	/// pixel in colour, so 300 MB, however small it is shown, while the file can be a few hundred bytes (ADR 0099, D9).
	/// </summary>
	private const long MaxPixelsInSeveralScans = 50_000_000;

	/// <summary>
	/// The most pixels a page may have to be adjusted: A4 or Legal at 600 dpi. All of it is decoded, at 4 bytes a pixel, and
	/// so is the page made from it (ADR 0103, D7).
	/// </summary>
	private const long MaxPixelsAdjusted = 50_000_000;

	/// <summary>The least that is left of a page each way when it is cropped, in millimetres.</summary>
	public const double MinKept = 5;

	/// <summary>How far a length may be off by rounding, in millimetres.</summary>
	private const double Tolerance = 0.001;

	/// <summary>How many quarter turns make a whole one.</summary>
	private const int QuarterTurns = 4;

	/// <summary>How many pages there are.</summary>
	private int total;

	/// <summary>
	/// Initialises a new instance of the <see cref="PageItem"/> class.
	/// </summary>
	/// <param name="jpeg">The JPEG.</param>
	/// <param name="resolution">The resolution it was scanned at, or <see langword="null"/>.</param>
	/// <param name="pixelWidth">Its width in pixels, as its header says.</param>
	/// <param name="pixelHeight">Its height in pixels.</param>
	/// <param name="orientation">How it is stored, as EXIF numbers it: 1 is upright.</param>
	/// <param name="hasSeveralScans">Whether it is stored in several scans, as a progressive JPEG is.</param>
	public PageItem(byte[] jpeg, int? resolution, int pixelWidth, int pixelHeight, int orientation = 1, bool hasSeveralScans = false)
	{
		ArgumentNullException.ThrowIfNull(jpeg);

		this.Jpeg = jpeg;
		this.Resolution = resolution;
		this.PixelWidth = pixelWidth;
		this.PixelHeight = pixelHeight;
		this.Orientation = orientation;
		this.HasSeveralScans = hasSeveralScans;
		this.Dpi = (resolution ?? ScanOptions.PreferredResolution, resolution ?? ScanOptions.PreferredResolution);
	}

	/// <summary>Gets the JPEG, as the scanner sent it.</summary>
	public byte[] Jpeg { get; }

	/// <summary>Gets the resolution it was scanned at, or <see langword="null"/> if the scan system didn't say.</summary>
	public int? Resolution { get; }

	/// <summary>Gets its width in pixels as stored, so it can be decoded no larger than it is shown.</summary>
	public int PixelWidth { get; }

	/// <summary>Gets its height in pixels as stored.</summary>
	public int PixelHeight { get; }

	/// <summary>Gets the resolution its size on paper follows from, across and down as stored, which is only what the file
	/// says if the scan system didn't.</summary>
	public (double X, double Y) Dpi { get; init; }

	/// <summary>
	/// Gets how it is stored, as EXIF numbers it: 1 is upright, and from 5 it is on its side. The PDF goes by it too, so the
	/// user sees the page as they will get it.
	/// </summary>
	public int Orientation { get; }

	/// <summary>
	/// Gets a value indicating whether it is stored in several scans, as a progressive JPEG is, so that decoding it takes
	/// memory for all of it, however small it is shown.
	/// </summary>
	public bool HasSeveralScans { get; }

	/// <summary>Gets a value indicating whether it can be shown without taking too much memory.</summary>
	public bool CanBeShown
	{
		get
		{
			return !this.HasSeveralScans || (long)this.PixelWidth * this.PixelHeight <= PageItem.MaxPixelsInSeveralScans;
		}
	}

	/// <summary>Gets a value indicating whether it can be adjusted without taking too much memory.</summary>
	public bool CanBeAdjusted
	{
		get
		{
			return PageItem.IsAdjustable(this.PixelWidth, this.PixelHeight);
		}
	}

	/// <summary>Gets its size on paper as the user sees it, turned, before anything is cut off, in millimetres.</summary>
	public (double Width, double Height) SeenSize
	{
		get
		{
			double width = Units.PointsToMillimetres(Units.DotsToPoints(this.PixelWidth, this.Dpi.X));
			double height = Units.PointsToMillimetres(Units.DotsToPoints(this.PixelHeight, this.Dpi.Y));

			return this.IsSeenSideways ? (height, width) : (width, height);
		}
	}

	/// <summary>Gets a value indicating whether what is stored as its width is its height as the user sees it.</summary>
	public bool IsSeenSideways
	{
		get
		{
			return ImageOrientation.IsSideways(this.Orientation) != (this.Rotation is RasterRotation.Clockwise90 or RasterRotation.Counterclockwise90);
		}
	}

	/// <summary>Gets what is cut off it, as the user sees it.</summary>
	public PageCrop SeenCrop
	{
		get
		{
			return this.Adjustments.Crop.Turn((int)this.Rotation);
		}
	}

	/// <summary>Gets a value indicating whether the user has adjusted it, so it has to be made again.</summary>
	public bool IsAdjusted
	{
		get
		{
			return this.Adjustments != PageAdjustments.None;
		}
	}

	/// <summary>Gets its place among the pages, from 1.</summary>
	[ObservableProperty]
	public partial int Number { get; private set; }

	/// <summary>Gets how far the user has turned it.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Name))]
	public partial RasterRotation Rotation { get; private set; }

	/// <summary>Gets what the user has done to it besides turning it. It goes by the page upright, so it stays with what is on
	/// the page when that is turned.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Name), nameof(IsAdjusted))]
	public partial PageAdjustments Adjustments { get; private set; } = PageAdjustments.None;

	/// <summary>Gets what it is called, such as "Page 2 of 5, turned right, adjusted": a screen reader says it when it
	/// changes.</summary>
	public string Name
	{
		get
		{
			string name = ScanDialogStrings.FormatPageName
			(
				this.Number.ToString(CultureInfo.CurrentCulture),
				this.total.ToString(CultureInfo.CurrentCulture)
			);

			string turned = this.Rotation switch
			{
				RasterRotation.Clockwise90 => ScanDialogStrings.FormatPageTurnedRight(name),
				RasterRotation.Half => ScanDialogStrings.FormatPageTurnedHalf(name),
				RasterRotation.Counterclockwise90 => ScanDialogStrings.FormatPageTurnedLeft(name),
				_ => name
			};

			return this.IsAdjusted ? ScanDialogStrings.FormatPageAdjusted(turned) : turned;
		}
	}

	/// <summary>
	/// Says whether a page of some size can be adjusted without taking too much memory.
	/// </summary>
	/// <param name="pixelWidth">Its width in pixels.</param>
	/// <param name="pixelHeight">Its height in pixels.</param>
	/// <returns>Whether it can.</returns>
	public static bool IsAdjustable(int pixelWidth, int pixelHeight)
	{
		return (long)pixelWidth * pixelHeight <= PageItem.MaxPixelsAdjusted;
	}

	/// <summary>
	/// Gives it its place.
	/// </summary>
	/// <param name="number">Its place, from 1.</param>
	/// <param name="total">How many pages there are.</param>
	public void Place(int number, int total)
	{
		if (number == this.Number && total == this.total)
		{
			return;
		}

		this.total = total;
		this.Number = number;
		this.OnPropertyChanged(nameof(this.Name));
	}

	/// <summary>
	/// Turns it further.
	/// </summary>
	/// <param name="isClockwise">Whether a quarter to the right, rather than to the left.</param>
	public void Turn(bool isClockwise)
	{
		int turns = (int)this.Rotation + (isClockwise ? 1 : PageItem.QuarterTurns - 1);
		this.Rotation = (RasterRotation)(turns % PageItem.QuarterTurns);
	}

	/// <summary>
	/// Turns it upside down.
	/// </summary>
	public void TurnHalf()
	{
		this.Rotation = (RasterRotation)(((int)this.Rotation + (PageItem.QuarterTurns / 2)) % PageItem.QuarterTurns);
	}

	/// <summary>
	/// Adjusts it, in place of how it was adjusted before.
	/// </summary>
	/// <param name="seen">What to do to it, with what is cut off as the user sees the page.</param>
	/// <returns>Whether it is done. If the page is too large to adjust, or less than <see cref="MinKept"/> would be left of
	/// it, it stays as it was.</returns>
	public bool TryAdjust(PageAdjustments seen)
	{
		ArgumentNullException.ThrowIfNull(seen);

		PageCrop crop = seen.Crop;
		(double width, double height) = this.SeenSize;

		if (seen != PageAdjustments.None && !(this.CanBeAdjusted && fits(width, crop.Left + crop.Right) && fits(height, crop.Top + crop.Bottom)))
		{
			return false;
		}

		this.Adjustments = seen with { Crop = crop.Turn(-(int)this.Rotation) };

		return true;

		static bool fits(double size, double cut)
		{
			return cut == 0 || size - cut >= PageItem.MinKept - PageItem.Tolerance;
		}
	}

	/// <summary>
	/// Makes the page the app gets.
	/// </summary>
	/// <param name="made">Its JPEG as it was adjusted, or <see langword="null"/> for the one that was scanned.</param>
	/// <returns>The page.</returns>
	public ScannedPage ToScannedPage(byte[]? made = null)
	{
		return new ScannedPage(made ?? this.Jpeg, this.Resolution, this.Rotation);
	}
}
