using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Views;

/// <summary>
/// Shows a scanned page as large as fits, turned and adjusted as the user did. It is decoded off the UI thread, and no larger
/// than it is shown (ADR 0099, D9), and adjusted there too (ADR 0103, D6).
/// </summary>
internal sealed class PagePicture : Control
{
	/// <summary>Defines the <see cref="Page"/> property.</summary>
	public static readonly StyledProperty<PageItem?> PageProperty = AvaloniaProperty.Register<PagePicture, PageItem?>(nameof(PagePicture.Page));

	/// <summary>Defines the <see cref="IsWhole"/> property.</summary>
	public static readonly StyledProperty<bool> IsWholeProperty = AvaloniaProperty.Register<PagePicture, bool>(nameof(PagePicture.IsWhole));

	/// <summary>Defines the <see cref="Preview"/> property.</summary>
	public static readonly StyledProperty<PageAdjustments?> PreviewProperty = AvaloniaProperty.Register<PagePicture, PageAdjustments?>(nameof(PagePicture.Preview));

	/// <summary>Defines the <see cref="IsUnreadable"/> property.</summary>
	public static readonly DirectProperty<PagePicture, bool> IsUnreadableProperty = AvaloniaProperty.RegisterDirect<PagePicture, bool>
	(
		nameof(PagePicture.IsUnreadable),
		image => image.IsUnreadable
	);

	/// <summary>The steps a picture's width goes in, in pixels, so it isn't decoded for every pixel a window grows.</summary>
	private const int WidthStep = 128;

	/// <summary>
	/// How many times finer than the whole page a small part of it is decoded, at most. All of the page is decoded, so a
	/// sharper picture of a scrap of it would take as much memory as the page at full size.
	/// </summary>
	private const double MaxEnlargement = 3;

	/// <summary>
	/// How many pixels a page has at most where its shades are changed for the screen, before it is made smaller: about A4 at
	/// 300 dpi. Changed when it is small already, thin print would come out too light, or vanish.
	/// </summary>
	private const double MaxFinePixels = 9_000_000;

	/// <summary>
	/// Lets one page in several scans be decoded at a time, in the list and beside it: each takes memory for all of it,
	/// however small it is shown.
	/// </summary>
	private static readonly SemaphoreSlim SeveralScansTurn = new SemaphoreSlim(1, 1);

	/// <summary>
	/// Lets one page at a time be there as fine as its shades are changed at. When every page in the list changes at once,
	/// they would otherwise take hundreds of megabytes together.
	/// </summary>
	private static readonly SemaphoreSlim FineTurn = new SemaphoreSlim(1, 1);

	/// <summary>The page this follows, while it is in a window.</summary>
	private PageItem? followed;

	/// <summary>The page the picture is of, also when it couldn't be decoded.</summary>
	private PageItem? decoded;

	/// <summary>How wide the picture was decoded, before turning, in pixels.</summary>
	private int decodedWidth;

	/// <summary>The picture, or <see langword="null"/>.</summary>
	private Bitmap? picture;

	/// <summary>The picture straightened and brightened, upright, or <see langword="null"/> while the page needs none.</summary>
	private Bitmap? adjusted;

	/// <summary>The picture that was adjusted, also when that failed.</summary>
	private Bitmap? adjustedFrom;

	/// <summary>What was done to it.</summary>
	private PageAdjustments adjustedAs = PageAdjustments.None;

	/// <summary>The page as fine as its shades are changed at, while the user tries them, or <see langword="null"/>.</summary>
	private WriteableBitmap? fine;

	/// <summary>The page that is of, also when it couldn't be decoded.</summary>
	private PageItem? fineOf;

	/// <summary>Whether the page there is has yet to be adjusted for the first time. It isn't shown until then, or the user would
	/// see it as it was scanned for a moment each time they choose it.</summary>
	private bool isLookAwaited;

	/// <summary>Whether a page is being decoded.</summary>
	private bool isDecoding;

	/// <summary>Whether the picture is being adjusted.</summary>
	private bool isAdjusting;

	/// <summary>The window this is in, or <see langword="null"/>.</summary>
	private TopLevel? window;

	/// <summary>
	/// Initialises static members of the <see cref="PagePicture"/> class.
	/// </summary>
	static PagePicture()
	{
		AffectsRender<PagePicture>(TextElement.ForegroundProperty);
	}

	/// <summary>Gets or sets the page, or <see langword="null"/> for none.</summary>
	public PageItem? Page
	{
		get
		{
			return this.GetValue(PagePicture.PageProperty);
		}
		set
		{
			this.SetValue(PagePicture.PageProperty, value);
		}
	}

	/// <summary>Gets or sets a value indicating whether to show what is cut off the page too, as while the user crops it.</summary>
	public bool IsWhole
	{
		get
		{
			return this.GetValue(PagePicture.IsWholeProperty);
		}
		set
		{
			this.SetValue(PagePicture.IsWholeProperty, value);
		}
	}

	/// <summary>Gets or sets what to show done to the page, as while the user tries it, or <see langword="null"/> for what has
	/// been done to it. What is cut off isn't taken from here.</summary>
	public PageAdjustments? Preview
	{
		get
		{
			return this.GetValue(PagePicture.PreviewProperty);
		}
		set
		{
			this.SetValue(PagePicture.PreviewProperty, value);
		}
	}

	/// <summary>Gets a value indicating whether the page can't be shown: it is damaged past its header, or would take too much memory.</summary>
	public bool IsUnreadable
	{
		get;
		private set
		{
			this.SetAndRaise(PagePicture.IsUnreadableProperty, ref field, value);
		}
	}

	/// <summary>
	/// Gets or sets what decodes a JPEG to a width. Tests replace it, as Avalonia's headless platform doesn't decode.
	/// </summary>
	public Func<Stream, int, Bitmap> Decoder { get; set; } = (jpeg, width) =>
		Bitmap.DecodeToWidth(jpeg, width, BitmapInterpolationMode.HighQuality);

	/// <summary>Gets the size of the picture, or <see langword="null"/> until there is one.</summary>
	public PixelSize? PictureSize
	{
		get
		{
			return this.picture?.PixelSize;
		}
	}

	/// <summary>Gets a value indicating whether the page is there as it should be, rather than still being decoded or
	/// adjusted.</summary>
	public bool IsSettled
	{
		get
		{
			return this.picture is not null && !this.isDecoding && !this.isAdjusting;
		}
	}

	/// <inheritdoc/>
	public override void Render(DrawingContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		if (this.Page is not PageItem page || this.IsUnreadable)
		{
			return;
		}

		(Rect shown, Point middle, double scale) = this.Fit(page, this.IsWhole ? default : page.SeenCrop);
		Size size = new Size(page.PixelWidth, page.PixelHeight) * scale;
		Matrix turn = Matrix.CreateRotation((int)page.Rotation * Math.PI / 2) * Matrix.CreateTranslation(middle.X, middle.Y);
		Bitmap? drawn = this.picture;

		if (this.adjusted is not null)
		{
			// It is upright already
			drawn = this.adjusted;
			size = ImageOrientation.IsSideways(page.Orientation) ? new Size(size.Height, size.Width) : size;
		}
		else
		{
			turn = PagePicture.Orient(page.Orientation) * turn;
		}

		// Until it is there as it should be, the outline shows that a page is, and where
		if (drawn is not null && !this.isLookAwaited && ReferenceEquals(this.decoded, page))
		{
			using (context.PushClip(shown))
			using (context.PushTransform(turn))
			{
				context.DrawImage(drawn, new Rect(-size.Width / 2, -size.Height / 2, size.Width, size.Height));
			}
		}

		using (context.PushOpacity(0.4))
		{
			context.DrawRectangle(new Pen(this.GetValue(TextElement.ForegroundProperty)), shown.Deflate(0.5));
		}
	}

	/// <summary>
	/// Finds where the whole page is shown while <see cref="IsWhole"/> is set.
	/// </summary>
	/// <returns>Its place in this control, as the user sees it, or nothing without a page.</returns>
	public Rect FindWhole()
	{
		return this.Page is PageItem page ? this.Fit(page, default).Shown : default;
	}

	/// <inheritdoc/>
	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		ArgumentNullException.ThrowIfNull(change);
		base.OnPropertyChanged(change);

		if (change.Property == PagePicture.PageProperty)
		{
			this.Follow();
		}
		else if (change.Property == Visual.BoundsProperty
			      || change.Property == PagePicture.IsWholeProperty
				  || change.Property == PagePicture.PreviewProperty)
		{
			this.Refresh();
		}
	}

	/// <inheritdoc/>
	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		this.window = TopLevel.GetTopLevel(this);
		this.window?.ScalingChanged += this.Window_ScalingChanged;
		this.Follow();
	}

	/// <inheritdoc/>
	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnDetachedFromVisualTree(e);
		this.window?.ScalingChanged -= this.Window_ScalingChanged;
		this.window = null;
		this.Follow();
		this.Show(null, null, 0);
	}

	/// <summary>
	/// Puts a picture upright that is stored another way, which the decoder doesn't do.
	/// </summary>
	/// <param name="orientation">How it is stored, as EXIF numbers it.</param>
	/// <returns>What to turn or mirror it by, around its middle.</returns>
	internal static Matrix Orient(int orientation)
	{
		(int rowX, int rowY, int columnX, int columnY) = ImageOrientation.Turn(orientation);

		return new Matrix(rowX, rowY, columnX, columnY, 0, 0);
	}

	/// <summary>
	/// Decodes a page off the UI thread, once there is memory for it.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="width">How wide, in pixels, before turning.</param>
	/// <returns>The picture, or <see langword="null"/> if it can't be shown, or is no longer wanted.</returns>
	private async Task<Bitmap?> DecodeInTurnAsync(PageItem page, int width)
	{
		if (!page.CanBeShown)
		{
			return null;
		}

		if (!page.HasSeveralScans)
		{
			return await Task.Run(() => this.Decode(page, width)).ConfigureAwait(true);
		}

		await PagePicture.SeveralScansTurn.WaitAsync().ConfigureAwait(true);

		try
		{
			// Another page may be wanted since, or none
			return ReferenceEquals(page, this.followed) ? await Task.Run(() => this.Decode(page, width)).ConfigureAwait(true) : null;
		}
		finally
		{
			PagePicture.SeveralScansTurn.Release();
		}
	}

	/// <summary>
	/// Decodes a page.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="width">How wide, in pixels, before turning.</param>
	/// <returns>The picture, or <see langword="null"/> if it is damaged.</returns>
	private Bitmap? Decode(PageItem page, int width)
	{
		try
		{
			using MemoryStream jpeg = new MemoryStream(page.Jpeg, writable: false);

			return this.Decoder(jpeg, width);
		}
		catch (Exception)
		{
			// Whatever the decoder makes of it: the page is kept as the scanner sent it, and only can't be shown
			return null;
		}
	}

	/// <summary>
	/// Follows the page there is now, for when it is turned or adjusted.
	/// </summary>
	private void Follow()
	{
		PageItem? page = this.window is null ? null : this.Page;

		if (!ReferenceEquals(page, this.followed))
		{
			this.followed?.PropertyChanged -= this.Page_PropertyChanged;
			this.followed = page;
			this.followed?.PropertyChanged += this.Page_PropertyChanged;
			this.IsUnreadable = false;
		}

		this.Refresh();
	}

	/// <summary>
	/// Decodes the page larger if the window went to a screen with smaller pixels.
	/// </summary>
	/// <param name="sender">The window.</param>
	/// <param name="e">Nothing.</param>
	private void Window_ScalingChanged(object? sender, EventArgs e)
	{
		this.Refresh();
	}

	/// <summary>
	/// Shows the page as it is now turned and adjusted.
	/// </summary>
	/// <param name="sender">The page.</param>
	/// <param name="e">What changed.</param>
	private void Page_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(PageItem.Rotation) or nameof(PageItem.Adjustments))
		{
			this.Refresh();
		}
	}

	/// <summary>
	/// Draws the page again, and decodes it if there is no picture of it, or only a smaller one.
	/// </summary>
	private void Refresh()
	{
		this.InvalidateVisual();

		if (!this.isDecoding)
		{
			_ = this.DecodeAsync();
		}

		if (!this.isAdjusting)
		{
			_ = this.AdjustAsync();
		}
	}

	/// <summary>
	/// Finds what is done to the page there is now, but for what is cut off.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>What is done to it.</returns>
	private PageAdjustments ChooseLook(PageItem page)
	{
		return (this.Preview ?? page.Adjustments) with { Crop = default };
	}

	/// <summary>
	/// Adjusts the picture as is wanted, one at a time, until it is as wanted now. While the user drags a slider, what came
	/// in between is passed over.
	/// </summary>
	/// <returns>A task that completes when it is, which never fails.</returns>
	private async Task AdjustAsync()
	{
		this.isAdjusting = true;

		while (this.picture is Bitmap source && this.decoded is PageItem page && this.ChooseLook(page) is PageAdjustments look
			&& !(ReferenceEquals(source, this.adjustedFrom) && look == this.adjustedAs))
		{
			Bitmap? made = look == PageAdjustments.None ? null : await this.MakeAdjustedAsync(source, page, look).ConfigureAwait(true);

			// Another picture may be there by now, or none
			if (ReferenceEquals(source, this.picture))
			{
				this.ShowAdjusted(source, look, made);
			}
			else
			{
				made?.Dispose();
			}
		}

		// It takes much memory, so it is kept only while the user tries one shade after another
		if (this.Preview is null || !ReferenceEquals(this.fineOf, this.followed))
		{
			this.LetGoOfFine();
		}

		this.isAdjusting = false;
	}

	/// <summary>
	/// Adjusts the picture off the UI thread, with the same code that makes the page for the app.
	/// </summary>
	/// <param name="source">The picture.</param>
	/// <param name="page">The page it is of.</param>
	/// <param name="look">What to do to it.</param>
	/// <returns>The adjusted picture, or <see langword="null"/> if that failed, as for want of memory, or it is no longer
	/// wanted. The page is then shown as it was scanned.</returns>
	private async Task<Bitmap?> MakeAdjustedAsync(Bitmap source, PageItem page, PageAdjustments look)
	{
		try
		{
			PixelSize size = source.PixelSize;
			bool isToned = (look.Brightness, look.Contrast) != (0, 0);

			if (isToned && PagePicture.ChooseFineWidth(page) > size.Width)
			{
				using WriteableBitmap? toned = await this.ToneInTurnAsync(source, page, look).ConfigureAwait(true);

				if (toned is not null)
				{
					return await PagePicture.AdjustSmallAsync(toned, page, look with { Brightness = 0, Contrast = 0 }).ConfigureAwait(true);
				}
			}

			if (!ReferenceEquals(source, this.picture))
			{
				return null;
			}

			// On this thread, as the picture may be let go of meanwhile. It is no larger than the screen
			using WriteableBitmap scanned = PagePixels.Copy(source);

			return await PagePicture.AdjustSmallAsync(scanned, page, look).ConfigureAwait(true);
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>
	/// Changes the shades of a page at its finest and makes it as small as its picture, once there is memory for it.
	/// </summary>
	/// <param name="source">The picture.</param>
	/// <param name="page">The page it is of.</param>
	/// <param name="look">What to do to it.</param>
	/// <returns>The smaller picture, as stored, or <see langword="null"/> if that failed, or it is no longer wanted.</returns>
	private async Task<WriteableBitmap?> ToneInTurnAsync(Bitmap source, PageItem page, PageAdjustments look)
	{
		PixelSize size = source.PixelSize;
		await PagePicture.FineTurn.WaitAsync().ConfigureAwait(true);

		try
		{
			// The page may have been scrolled out of sight since
			return ReferenceEquals(source, this.picture) && await this.FindFineAsync(page).ConfigureAwait(true) is WriteableBitmap whole
				? await Task.Run(() => PagePixels.Shrink(whole, size, look)).ConfigureAwait(true)
				: null;
		}
		catch (Exception)
		{
			// As for want of memory. The picture there is does too, though thin print may come out too light
			return null;
		}
		finally
		{
			// The next page has to have the memory, unless the user is trying one shade after another
			if (this.Preview is null)
			{
				this.LetGoOfFine();
			}

			PagePicture.FineTurn.Release();
		}
	}

	/// <summary>
	/// Adjusts a smaller picture of a page off the UI thread.
	/// </summary>
	/// <param name="scanned">The picture, as stored.</param>
	/// <param name="page">The page it is of.</param>
	/// <param name="look">What to do to it.</param>
	/// <returns>The adjusted picture, upright.</returns>
	private static async Task<Bitmap?> AdjustSmallAsync(WriteableBitmap scanned, PageItem page, PageAdjustments look)
	{
		PixelSize size = scanned.PixelSize;

		AdjustedPage? made = AdjustedPage.Create
		(
			size.Width,
			size.Height,
			page.Orientation,
			page.Dpi.X * size.Width / page.PixelWidth,
			page.Dpi.Y * size.Height / page.PixelHeight,
			look
		);

		return made is null ? null : await Task.Run(() => PagePixels.Adjust(scanned, made, CancellationToken.None)).ConfigureAwait(true);
	}

	/// <summary>
	/// Gives the page as fine as its shades have to be changed at, decoding it if that wasn't done yet.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>Its pixels, as stored, or <see langword="null"/> if it can't be decoded, or is no longer wanted.</returns>
	private async Task<WriteableBitmap?> FindFineAsync(PageItem page)
	{
		if (!ReferenceEquals(page, this.fineOf))
		{
			this.LetGoOfFine();
			using Bitmap? whole = await this.DecodeInTurnAsync(page, PagePicture.ChooseFineWidth(page)).ConfigureAwait(true);
			this.fine = whole is null ? null : await Task.Run(() => PagePixels.Copy(whole)).ConfigureAwait(true);
			this.fineOf = page;
		}

		return this.fine;
	}

	/// <summary>
	/// Lets go of the page at its finest. Only <see cref="AdjustAsync"/> may, as another thread reads it meanwhile.
	/// </summary>
	private void LetGoOfFine()
	{
		this.fine?.Dispose();
		this.fine = null;
		this.fineOf = null;
	}

	/// <summary>
	/// Chooses how wide to decode a page to change its shades.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The width in pixels: all of it, unless it has more than <see cref="MaxFinePixels"/>.</returns>
	private static int ChooseFineWidth(PageItem page)
	{
		double pixels = (double)page.PixelWidth * page.PixelHeight;

		return (int)(page.PixelWidth * Math.Sqrt(Math.Min(1, PagePicture.MaxFinePixels / pixels)));
	}

	/// <summary>
	/// Shows an adjusted picture in place of the one there is.
	/// </summary>
	/// <param name="source">The picture it was made from, or <see langword="null"/>.</param>
	/// <param name="look">What was done to it.</param>
	/// <param name="made">The adjusted picture, or <see langword="null"/>.</param>
	private void ShowAdjusted(Bitmap? source, PageAdjustments look, Bitmap? made)
	{
		this.adjusted?.Dispose();
		this.adjusted = made;
		this.adjustedFrom = source;
		this.adjustedAs = look;
		this.isLookAwaited = false;
		this.InvalidateVisual();
	}

	/// <summary>
	/// Decodes what is wanted, one at a time, until the picture is of the page there is now.
	/// </summary>
	/// <returns>A task that completes when it is, which never fails.</returns>
	private async Task DecodeAsync()
	{
		this.isDecoding = true;

		while (this.followed is PageItem page && this.ChooseWidth(page) is int width && width > 0)
		{
			if (ReferenceEquals(page, this.decoded) && width <= this.decodedWidth)
			{
				break;
			}

			Bitmap? made = await this.DecodeInTurnAsync(page, width).ConfigureAwait(true);

			// Another page may be wanted by now, or none
			if (ReferenceEquals(page, this.followed))
			{
				this.Show(page, made, width);
			}
			else
			{
				made?.Dispose();
			}
		}

		this.isDecoding = false;
	}

	/// <summary>
	/// Shows a picture in place of the one there is.
	/// </summary>
	/// <param name="page">The page it is of, or <see langword="null"/>.</param>
	/// <param name="made">The picture, or <see langword="null"/>.</param>
	/// <param name="width">How wide it was decoded.</param>
	private void Show(PageItem? page, Bitmap? made, int width)
	{
		if (!ReferenceEquals(page, this.decoded))
		{
			this.ShowAdjusted(null, PageAdjustments.None, null);
			this.isLookAwaited = page is not null && this.ChooseLook(page) != PageAdjustments.None;
		}

		this.picture?.Dispose();
		this.picture = made;
		this.decoded = page;
		this.decodedWidth = width;
		this.IsUnreadable = page is not null && made is null;
		this.InvalidateVisual();

		if (!this.isAdjusting)
		{
			_ = this.AdjustAsync();
		}
	}

	/// <summary>
	/// Finds where the page is shown, as large as fits.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="crop">What isn't shown of it, as the user sees it.</param>
	/// <returns>The place of what is shown, where the middle of the whole page would then be, and how large a pixel of it
	/// is.</returns>
	private (Rect Shown, Point Middle, double Scale) Fit(PageItem page, PageCrop crop)
	{
		Size size = page.IsSeenSideways ? new Size(page.PixelHeight, page.PixelWidth) : new Size(page.PixelWidth, page.PixelHeight);
		(double width, double height) = page.SeenSize;
		Size kept = new Size(size.Width * (1 - ((crop.Left + crop.Right) / width)), size.Height * (1 - ((crop.Top + crop.Bottom) / height)));
		double scale = Math.Min(this.Bounds.Width / kept.Width, this.Bounds.Height / kept.Height);
		Rect shown = new Rect(this.Bounds.Size).CenterRect(new Rect(kept * scale));

		// Half of what one side loses more than the other
		Point middle = shown.Center + new Point
		(
			(crop.Right - crop.Left) / width * size.Width * scale / 2,
			(crop.Bottom - crop.Top) / height * size.Height * scale / 2
		);

		return (shown, middle, scale);
	}

	/// <summary>
	/// Chooses how wide to decode a page.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The width in pixels, before it is turned: as many as the screen has there, or a little more, but no more
	/// than the page has; or 0 where there is no room for it.</returns>
	private int ChooseWidth(PageItem page)
	{
		double whole = this.Fit(page, default).Scale;
		double scale = this.IsWhole ? whole : Math.Min(this.Fit(page, page.SeenCrop).Scale, whole * PagePicture.MaxEnlargement);
		double pixels = page.PixelWidth * scale * (this.window?.RenderScaling ?? 1);

		return Math.Min((int)Math.Ceiling(pixels / PagePicture.WidthStep) * PagePicture.WidthStep, page.PixelWidth);
	}
}
