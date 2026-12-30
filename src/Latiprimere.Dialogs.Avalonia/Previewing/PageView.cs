using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Latiprimere.Dialogs.Avalonia.Previewing;

/// <summary>
/// Draws a page on its paper, as large as fits, with the edges the printer can't print on marked, and faded if it isn't
/// printed.
/// </summary>
[SuppressMessage
(
	"Reliability",
	"CA1001:Types that own disposable fields should be disposable",
	Justification = "Avalonia never disposes controls: the bitmap is disposed when the picture changes and when the control leaves the window."
)]
internal sealed class PageView : Control
{
	/// <summary>The page to draw.</summary>
	public static readonly StyledProperty<PagePicture?> PictureProperty = AvaloniaProperty.Register<PageView, PagePicture?>(nameof(Picture));

	/// <summary>The room around the paper, for its outline.</summary>
	private const double Gap = 4;

	/// <summary>The resolution at which one of the picture's pixels is one of Avalonia's units.</summary>
	private const double UnscaledDpi = 96;

	/// <summary>How much of a page that isn't printed is hidden.</summary>
	private const double Fading = 0.7;

	/// <summary>The paper's outline.</summary>
	private static readonly IPen PaperPen = new Pen(Brushes.Gray);

	/// <summary>The outline of where the printer can print.</summary>
	private static readonly IPen AreaPen = new Pen(Brushes.Gray, 1, DashStyle.Dash);

	/// <summary>The white over a page that isn't printed.</summary>
	private static readonly IBrush FadingBrush = new SolidColorBrush(Colors.White, PageView.Fading);

	/// <summary>The bitmap of <see cref="bitmapPicture"/>.</summary>
	private Bitmap? bitmap;

	/// <summary>The picture the bitmap was made from.</summary>
	private PagePicture? bitmapPicture;

	/// <summary>
	/// Initialises static members of the <see cref="PageView"/> class: another picture draws it again.
	/// </summary>
	static PageView()
	{
		Visual.AffectsRender<PageView>(PageView.PictureProperty);
	}

	/// <summary>Gets or sets the page to draw.</summary>
	public PagePicture? Picture
	{
		get
		{
			return this.GetValue(PageView.PictureProperty);
		}

		set
		{
			this.SetValue(PageView.PictureProperty, value);
		}
	}

	/// <summary>Gets the room for the paper, in Avalonia's units.</summary>
	public Size Room
	{
		get
		{
			return new Size(Math.Max(0, this.Bounds.Width - (2 * PageView.Gap)), Math.Max(0, this.Bounds.Height - (2 * PageView.Gap)));
		}
	}

	/// <inheritdoc/>
	public override void Render(DrawingContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		base.Render(context);

		if (this.Picture is not PagePicture picture || this.Room.Width <= 0 || this.Room.Height <= 0)
		{
			return;
		}

		// In the middle, one millimetre being this many units
		double scale = Math.Min(this.Room.Width / picture.PaperWidth, this.Room.Height / picture.PaperHeight);
		Size size = new Size(picture.PaperWidth * scale, picture.PaperHeight * scale);
		Rect paper = new Rect(new Point((this.Bounds.Width - size.Width) / 2, (this.Bounds.Height - size.Height) / 2), size);

		context.DrawImage(this.GetBitmap(picture), paper);

		if (!picture.IsPrinted)
		{
			context.DrawRectangle(PageView.FadingBrush, null, paper);
		}

		if (picture.Margins is PageMargins margins && margins != PageMargins.None)
		{
			Thickness edges = new Thickness
			(
				margins.LeftMillimeters * scale,
				margins.TopMillimeters * scale,
				margins.RightMillimeters * scale,
				margins.BottomMillimeters * scale
			);

			context.DrawRectangle(null, PageView.AreaPen, paper.Deflate(edges));
		}

		context.DrawRectangle(null, PageView.PaperPen, paper);
	}

	/// <inheritdoc/>
	/// <remarks>A plain control is left out of what a screen reader is given, its name included.</remarks>
	protected override AutomationPeer OnCreateAutomationPeer()
	{
		return new PageAutomationPeer(this);
	}

	/// <inheritdoc/>
	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnDetachedFromVisualTree(e);

		// Made again if the control comes back
		this.bitmap?.Dispose();
		this.bitmap = null;
		this.bitmapPicture = null;
	}

	/// <summary>
	/// Makes a picture's bitmap, once.
	/// </summary>
	/// <param name="picture">The picture.</param>
	/// <returns>The bitmap.</returns>
	private Bitmap GetBitmap(PagePicture picture)
	{
		if (this.bitmap is Bitmap made && ReferenceEquals(picture, this.bitmapPicture))
		{
			return made;
		}

		this.bitmap?.Dispose();

		// The bitmap takes a copy, so the pixels stay put only while it is made
		GCHandle pinned = GCHandle.Alloc(picture.Pixels, GCHandleType.Pinned);

		try
		{
			this.bitmap = new Bitmap
			(
				PixelFormat.Bgra8888,
				AlphaFormat.Opaque,
				pinned.AddrOfPinnedObject(),
				new PixelSize(picture.PixelWidth, picture.PixelHeight),
				new Vector(PageView.UnscaledDpi, PageView.UnscaledDpi),
				picture.Pixels.Length / picture.PixelHeight
			);
		}
		finally
		{
			pinned.Free();
		}

		this.bitmapPicture = picture;

		return this.bitmap;
	}
}
