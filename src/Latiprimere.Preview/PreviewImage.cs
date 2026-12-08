using Latiprimere.Rendering;

namespace Latiprimere.Preview;

/// <summary>
/// A whole page of a preview as pixels, from <see cref="PreviewDocument.RenderPage"/>: rows top to bottom, in
/// <see cref="PixelFormat"/>.
/// </summary>
public sealed class PreviewImage
{
	private readonly byte[] pixels; // The rows, Stride bytes apart

	/// <summary>
	/// Initialises a new instance of the <see cref="PreviewImage"/> class.
	/// </summary>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	/// <param name="stride">The bytes from one row to the next.</param>
	/// <param name="pixelFormat">How the pixels are laid out.</param>
	/// <param name="pixels">The rows.</param>
	internal PreviewImage(int width, int height, int stride, RasterPixelFormat pixelFormat, byte[] pixels)
	{
		this.Width = width;
		this.Height = height;
		this.Stride = stride;
		this.PixelFormat = pixelFormat;
		this.pixels = pixels;
	}

	/// <summary>
	/// Gets the width in pixels.
	/// </summary>
	public int Width { get; }

	/// <summary>
	/// Gets the height in pixels.
	/// </summary>
	public int Height { get; }

	/// <summary>
	/// Gets the number of bytes from the start of one row to the next.
	/// </summary>
	public int Stride { get; }

	/// <summary>
	/// Gets how the pixels are laid out: <see cref="RasterPixelFormat.Bgra32"/>, four bytes a pixel in B, G, R and an
	/// unused byte, or <see cref="RasterPixelFormat.Gray8"/>, one byte of grey.
	/// </summary>
	public RasterPixelFormat PixelFormat { get; }

	/// <summary>
	/// Gets the pixels, <see cref="Stride"/> × <see cref="Height"/> bytes.
	/// </summary>
	public ReadOnlyMemory<byte> Pixels
	{
		get
		{
			return this.pixels;
		}
	}

	/// <summary>
	/// Writes the image as a PNG: 8-bit grey for a grey image, 8-bit RGB for a colour one.
	/// </summary>
	/// <param name="output">Where the PNG goes, from its current position. It isn't closed.</param>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
	/// <exception cref="IOException">The stream couldn't be written.</exception>
	public void WritePng(Stream output)
	{
		ArgumentNullException.ThrowIfNull(output);

		PngWriter.Write(output, this.pixels, this.Width, this.Height, this.Stride, this.PixelFormat);
	}

	/// <summary>
	/// Gives the image as a PNG: 8-bit grey for a grey image, 8-bit RGB for a colour one.
	/// </summary>
	/// <returns>The PNG file's bytes.</returns>
	public byte[] ToPng()
	{
		using MemoryStream output = new MemoryStream();
		this.WritePng(output);

		return output.ToArray();
	}
}
