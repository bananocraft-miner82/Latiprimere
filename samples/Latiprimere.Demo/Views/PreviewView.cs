using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Latiprimere.Demo.ViewModels.Printing;

namespace Latiprimere.Demo.Views;

/// <summary>
/// Draws a page of the preview: the paper to scale, where the printer can print on it, and the document on it, a
/// rendered PDF page, an image or lines of text.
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
	private const double DashLength = 4;        // The printable area's outline's dashes, in pixels
	private const int ImageDecodeWidth = 1200;  // An image is decoded at most this wide, whatever its size
	private const double Dpi = 96;              // The resolution a rendered page's bitmap claims

	private static readonly IPen PaperPen = new Pen(Brushes.Gray, 1);
	private static readonly IPen AreaPen = new Pen(Brushes.DodgerBlue, 1, new DashStyle([PreviewView.DashLength, PreviewView.DashLength], 0));
	private static readonly IBrush DimBrush = new SolidColorBrush(Colors.White, 0.7);
	private static readonly FontFamily Monospace = new FontFamily("Courier New, Cousine, Liberation Mono, DejaVu Sans Mono, Menlo, monospace");

	private Bitmap? bitmap;           // The picture's page or image, made once for each picture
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

		// The document, kept to the paper
		using (context.PushClip(paper))
		{
			Rect content = new Rect(
				paper.X + (picture.ContentX * scale),
				paper.Y + (picture.ContentY * scale),
				picture.ContentWidth * scale,
				picture.ContentHeight * scale);

			if (this.BitmapFor(picture) is Bitmap image)
			{
				context.DrawImage(image, content);
			}

			PreviewView.DrawLines(context, picture, content, scale);
		}

		// Where the printer can print, then the page faded if it isn't printed
		if (picture.Margins is PageMargins margins)
		{
			Rect area = new Rect(
				paper.X + (margins.LeftMillimeters * scale),
				paper.Y + (margins.TopMillimeters * scale),
				Math.Max(0, paper.Width - ((margins.LeftMillimeters + margins.RightMillimeters) * scale)),
				Math.Max(0, paper.Height - ((margins.TopMillimeters + margins.BottomMillimeters) * scale)));

			context.DrawRectangle(null, PreviewView.AreaPen, area);
		}

		if (picture.Dimmed)
		{
			context.DrawRectangle(PreviewView.DimBrush, null, paper);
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
	/// Draws a page of text, line by line, in a monospaced font.
	/// </summary>
	/// <param name="context">Where to draw.</param>
	/// <param name="picture">The page.</param>
	/// <param name="content">Where the text goes, in pixels.</param>
	/// <param name="scale">Pixels in a millimetre.</param>
	private static void DrawLines(DrawingContext context, PreviewPicture picture, Rect content, double scale)
	{
		Typeface typeface = new Typeface(PreviewView.Monospace);

		for (int index = 0; index < picture.Lines.Count; index++)
		{
			FormattedText line = new FormattedText(
				picture.Lines[index],
				CultureInfo.CurrentCulture,
				FlowDirection.LeftToRight,
				typeface,
				Math.Max(1, picture.FontSize * scale),
				Brushes.Black);

			context.DrawText(line, new Point(content.X, content.Y + (index * picture.LineHeight * scale)));
		}
	}

	/// <summary>
	/// Makes the picture's bitmap, once for each picture: a rendered page from its pixels, or an image decoded.
	/// </summary>
	/// <param name="picture">The page.</param>
	/// <returns>The bitmap, or null when the page has none, or its image can't be decoded.</returns>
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
		else if (picture.Image is byte[] image)
		{
			try
			{
				using MemoryStream stream = new MemoryStream(image);

				this.bitmap = Bitmap.DecodeToWidth(stream, PreviewView.ImageDecodeWidth, BitmapInterpolationMode.HighQuality);
			}
			catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or NotSupportedException or IOException)
			{
				// The preview says the image can't be read; the paper is still drawn
			}
		}

		return this.bitmap;
	}
}
