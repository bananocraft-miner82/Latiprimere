using System.Globalization;

namespace Latiprimere;

/// <summary>
/// A print resolution in dots per inch, across the page and down it, as <see cref="PrintOptions.Resolution"/> takes
/// it. Most printers use the same each way; some list resolutions such as 600 by 1200, finer down the page.
/// </summary>
public readonly record struct PrintResolution
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PrintResolution"/> struct.
	/// </summary>
	/// <param name="across">The dots per inch across the page, at least 1.</param>
	/// <param name="down">The dots per inch down the page, at least 1.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="across"/> or <paramref name="down"/> is less
	/// than 1.</exception>
	public PrintResolution(int across, int down)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(across, 1);
		ArgumentOutOfRangeException.ThrowIfLessThan(down, 1);

		this.Across = across;
		this.Down = down;
	}

	/// <summary>
	/// Gets the dots per inch across the page.
	/// </summary>
	public int Across { get; }

	/// <summary>
	/// Gets the dots per inch down the page.
	/// </summary>
	public int Down { get; }

	/// <summary>
	/// Makes a resolution the same across the page and down it.
	/// </summary>
	/// <param name="dpi">The dots per inch, at least 1.</param>
	/// <returns>The resolution.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="dpi"/> is less than 1.</exception>
	public static PrintResolution Symmetric(int dpi)
	{
		return new PrintResolution(dpi, dpi);
	}

	/// <summary>
	/// Writes the resolution as printers list it: <c>600</c>, or <c>600x1200</c> where it differs down the page.
	/// </summary>
	/// <returns>The resolution as text.</returns>
	public override string ToString()
	{
		return this.Across == this.Down
			? this.Across.ToString(CultureInfo.InvariantCulture)
			: string.Create(CultureInfo.InvariantCulture, $"{this.Across}x{this.Down}");
	}
}
