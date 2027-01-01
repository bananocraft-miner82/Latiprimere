using Latiprimere.Rendering;

namespace Latiprimere.Scanning.Dialogs.Avalonia;

/// <summary>
/// A page the user scanned, from <see cref="ScannedPages"/>.
/// </summary>
/// <remarks>
/// The dialog makes these. Make one yourself to test your own code without a scanner.
/// </remarks>
public sealed class ScannedPage
{
	/// <summary>The JPEG, or <see langword="null"/> once it is let go of.</summary>
	private byte[]? jpeg;

	/// <summary>
	/// Initialises a new instance of the <see cref="ScannedPage"/> class.
	/// </summary>
	/// <param name="jpeg">The JPEG, which is kept, not copied. It isn't read until it is saved.</param>
	/// <param name="resolution">The resolution it was scanned at, or <see langword="null"/>.</param>
	/// <param name="rotation">How far the user turned it.</param>
	/// <exception cref="ArgumentNullException"><paramref name="jpeg"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="resolution"/> is less than 1, or
	/// <paramref name="rotation"/> isn't a value the enum defines.</exception>
	public ScannedPage(byte[] jpeg, int? resolution = null, RasterRotation rotation = RasterRotation.None)
	{
		ArgumentNullException.ThrowIfNull(jpeg);

		if (resolution is not null)
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(resolution.Value, 1, nameof(resolution));
		}

		if (rotation is < RasterRotation.None or > RasterRotation.Counterclockwise90)
		{
			throw new ArgumentOutOfRangeException(nameof(rotation), rotation, null);
		}

		this.jpeg = jpeg;
		this.Resolution = resolution;
		this.Rotation = rotation;
	}

	/// <summary>
	/// Gets the page as the scanner sent it, unless the user adjusted it: a JPEG, not turned. Show or print it turned by
	/// <see cref="Rotation"/>.
	/// </summary>
	/// <remarks>What the user cut off a page isn't in it.</remarks>
	/// <exception cref="ObjectDisposedException">The <see cref="ScannedPages"/> it came from is disposed.</exception>
	public ReadOnlyMemory<byte> Jpeg
	{
		get
		{
			return this.GetBytes();
		}
	}

	/// <summary>
	/// Gets the resolution it was scanned at, in dots per inch, which gives the page its size; or <see langword="null"/> if
	/// the scan system didn't say. Go by this rather than by what the JPEG says of itself, which scanners often get wrong.
	/// </summary>
	public int? Resolution { get; }

	/// <summary>
	/// Gets how far the user turned it.
	/// </summary>
	public RasterRotation Rotation { get; }

	/// <summary>
	/// Opens the page for reading, as <see cref="Jpeg"/> has it.
	/// </summary>
	/// <returns>A stream at its start, which can't be written to.</returns>
	/// <exception cref="ObjectDisposedException">The <see cref="ScannedPages"/> it came from is disposed.</exception>
	public Stream OpenRead()
	{
		return new MemoryStream(this.GetBytes(), writable: false);
	}

	/// <summary>
	/// Lets go of the JPEG.
	/// </summary>
	internal void Release()
	{
		this.jpeg = null;
	}

	/// <summary>
	/// Gets the JPEG.
	/// </summary>
	/// <returns>Its bytes.</returns>
	/// <exception cref="ObjectDisposedException">It is let go of.</exception>
	private byte[] GetBytes()
	{
		return this.jpeg ?? throw new ObjectDisposedException(nameof(ScannedPages));
	}
}
