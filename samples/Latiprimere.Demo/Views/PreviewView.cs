using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Latiprimere.Demo.ViewModels.Printing;

namespace Latiprimere.Demo.Views;

/// <summary>
/// Draws a page scanned: the paper to scale, and the page rendered on it.
/// </summary>
[SuppressMessage(
	"Reliability",
	"CA1001:Types that own disposable fields should be disposable",
	Justification = "Avalonia never disposes controls: the bitmap is disposed when the picture changes and when the control leaves the window.")]
internal sealed class PreviewView : Control
{
	/// <summary>The page to draw.</summary>
	public static readonly StyledProperty<PreviewPicture?> PictureProperty =
		AvaloniaProperty.Register<PreviewView, PreviewPicture?>(nameof(Picture));

	private const double Padding = 12;          // Room around the paper, in pixels
	private const double Dpi = 96;              // The resolution a rendered page's bitmap claims

	private static readonly IPen PaperPen = new Pen(Brushes.Gray, 1);

	private Bitmap? bitmap;           // The picture's page, made once for each picture
	private PreviewPicture? drawnFor; // The picture the bitmap was made for

	/// <summary>
	/// Initialises static members of the <see cref="PreviewView"/> class: a new picture redraws it.
	/// </summary>
	static PreviewView()
	{
		Control.AffectsRender<PreviewView>(PreviewView.PictureProperty);
	}

	/// <summary>Gets or sets the page to draw.</summary>
	public PreviewPicture? Picture
	{
		get
		{
			return this.GetValue(PreviewView.PictureProperty);
		}

		set
		{
			this.SetValue(PreviewView.PictureProperty, value);
		}
	}

	/// <inheritdoc/>
	public override void Render(DrawingContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		base.Render(context);

		PreviewPicture? picture = this.Picture;
		double roomWidth = this.Bounds.Width - (2 * PreviewView.Padding);
		double roomHeight = this.Bounds.Height - (2 * PreviewView.Padding);

		if (picture == null || picture.PaperWidth <= 0 || picture.PaperHeight <= 0 || roomWidth <= 0 || roomHeight <= 0)
		{
			return;
		}

		// The paper, as large as fits, in the middle; one millimetre is this many pixels
		double scale = Math.Min(roomWidth / picture.PaperWidth, roomHeight / picture.PaperHeight);
		Rect paper = new Rect(
			(this.Bounds.Width - (picture.PaperWidth * scale)) / 2,
			(this.Bounds.Height - (picture.PaperHeight * scale)) / 2,
			picture.PaperWidth * scale,
			picture.PaperHeight * scale);

		context.DrawRectangle(Brushes.White, PreviewView.PaperPen, paper);

		// The page, which covers the paper
		if (this.BitmapFor(picture) is Bitmap page)
		{
			context.DrawImage(page, paper);
		}
	}

	/// <inheritdoc/>
	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnDetachedFromVisualTree(e);

		// Made again from the picture if the control comes back
		this.bitmap?.Dispose();
		this.bitmap = null;
		this.drawnFor = null;
	}

	/// <summary>
	/// Makes the picture's bitmap from its pixels, once for each picture.
	/// </summary>
	/// <param name="picture">The page.</param>
	/// <returns>The bitmap, or null when the page has no pixels.</returns>
	private Bitmap? BitmapFor(PreviewPicture picture)
	{
		if (ReferenceEquals(picture, this.drawnFor))
		{
			return this.bitmap;
		}

		this.bitmap?.Dispose();
		this.bitmap = null;
		this.drawnFor = picture;

		if (picture.Pixels is byte[] pixels && picture.PixelWidth > 0 && picture.PixelHeight > 0)
		{
			// The pixels are copied into the bitmap, so they are pinned only while it is made
			GCHandle pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);

			try
			{
				this.bitmap = new Bitmap(
					PixelFormat.Bgra8888,
					AlphaFormat.Opaque,
					pinned.AddrOfPinnedObject(),
					new PixelSize(picture.PixelWidth, picture.PixelHeight),
					new Vector(PreviewView.Dpi, PreviewView.Dpi),
					picture.PixelWidth * 4);
			}
			finally
			{
				pinned.Free();
			}
		}

		return this.bitmap;
	}
}
