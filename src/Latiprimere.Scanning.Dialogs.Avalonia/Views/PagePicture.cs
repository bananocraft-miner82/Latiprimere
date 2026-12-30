using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Latiprimere.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Views;

/// <summary>
/// Shows a scanned page as large as fits, turned as the user turned it. It is decoded off the UI thread, and no larger than
/// it is shown (ADR 0099, D9).
/// </summary>
internal sealed class PagePicture : Control
{
	/// <summary>Defines the <see cref="Page"/> property.</summary>
	public static readonly StyledProperty<PageItem?> PageProperty = AvaloniaProperty.Register<PagePicture, PageItem?>(nameof(PagePicture.Page));

	/// <summary>Defines the <see cref="IsUnreadable"/> property.</summary>
	public static readonly DirectProperty<PagePicture, bool> IsUnreadableProperty = AvaloniaProperty.RegisterDirect<PagePicture, bool>
	(
		nameof(PagePicture.IsUnreadable),
		image => image.IsUnreadable
	);

	/// <summary>The steps a picture's width goes in, in pixels, so it isn't decoded for every pixel a window grows.</summary>
	private const int WidthStep = 128;

	/// <summary>
	/// Lets one page in several scans be decoded at a time, in the list and beside it: each takes memory for all of it,
	/// however small it is shown.
	/// </summary>
	private static readonly SemaphoreSlim SeveralScansTurn = new SemaphoreSlim(1, 1);

	/// <summary>The page this follows, while it is in a window.</summary>
	private PageItem? followed;

	/// <summary>The page the picture is of, also when it couldn't be decoded.</summary>
	private PageItem? decoded;

	/// <summary>How wide the picture was decoded, before turning, in pixels.</summary>
	private int decodedWidth;

	/// <summary>The picture, or <see langword="null"/>.</summary>
	private Bitmap? picture;

	/// <summary>Whether a page is being decoded.</summary>
	private bool isDecoding;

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

	/// <inheritdoc/>
	public override void Render(DrawingContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		if (this.Page is not PageItem page || this.IsUnreadable)
		{
			return;
		}

		Size size = this.FitUnturned(page);
		RasterRotation rotation = page.Rotation;
		Matrix turn = PagePicture.Orient(page.Orientation)
			* Matrix.CreateRotation((int)rotation * Math.PI / 2)
			* Matrix.CreateTranslation(this.Bounds.Width / 2, this.Bounds.Height / 2);
		Rect place = new Rect(-size.Width / 2, -size.Height / 2, size.Width, size.Height);

		using (context.PushTransform(turn))
		{
			// Until it is there, the outline shows that a page is, and where
			if (this.picture is not null && ReferenceEquals(this.decoded, page))
			{
				context.DrawImage(this.picture, place);
			}

			using (context.PushOpacity(0.4))
			{
				context.DrawRectangle(new Pen(this.GetValue(TextElement.ForegroundProperty)), place.Deflate(0.5));
			}
		}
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
		else if (change.Property == Visual.BoundsProperty)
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
		return orientation switch
		{
			2 => new Matrix(-1, 0, 0, 1, 0, 0),
			3 => new Matrix(-1, 0, 0, -1, 0, 0),
			4 => new Matrix(1, 0, 0, -1, 0, 0),
			5 => new Matrix(0, 1, 1, 0, 0, 0),
			6 => new Matrix(0, 1, -1, 0, 0, 0),
			7 => new Matrix(0, -1, -1, 0, 0, 0),
			8 => new Matrix(0, -1, 1, 0, 0, 0),
			_ => Matrix.Identity
		};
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
	/// Follows the page there is now, for when it is turned.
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
	/// Shows the page as it is now turned.
	/// </summary>
	/// <param name="sender">The page.</param>
	/// <param name="e">What changed.</param>
	private void Page_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(PageItem.Rotation))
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
		this.picture?.Dispose();
		this.picture = made;
		this.decoded = page;
		this.decodedWidth = width;
		this.IsUnreadable = page is not null && made is null;
		this.InvalidateVisual();
	}

	/// <summary>
	/// Finds how large the page is shown.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>Its size before it is turned, so that it fits once it is.</returns>
	private Size FitUnturned(PageItem page)
	{
		Size size = new Size(page.PixelWidth, page.PixelHeight);
		bool isTurned = page.Rotation is RasterRotation.Clockwise90 or RasterRotation.Counterclockwise90;
		bool isSideways = isTurned != page.Orientation >= 5;
		Size shown = isSideways ? new Size(size.Height, size.Width) : size;

		return size * Math.Min(this.Bounds.Width / shown.Width, this.Bounds.Height / shown.Height);
	}

	/// <summary>
	/// Chooses how wide to decode a page.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The width in pixels, before it is turned: as many as the screen has there, or a little more, but no more
	/// than the page has; or 0 where there is no room for it.</returns>
	private int ChooseWidth(PageItem page)
	{
		double pixels = this.FitUnturned(page).Width * (this.window?.RenderScaling ?? 1);

		return Math.Min((int)Math.Ceiling(pixels / PagePicture.WidthStep) * PagePicture.WidthStep, page.PixelWidth);
	}
}
