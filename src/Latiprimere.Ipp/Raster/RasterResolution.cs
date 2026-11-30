using System.Globalization;

namespace Latiprimere.Ipp.Raster;

/// <summary>
/// A raster resolution in dots per inch, across the page and down it. Most printers use the same each way; some
/// inkjets list PWG raster resolutions such as 600 by 1200, finer down the page than across.
/// </summary>
/// <param name="Across">The dots per inch across the page.</param>
/// <param name="Down">The lines per inch down the page.</param>
internal readonly record struct RasterResolution(int Across, int Down)
{
	/// <summary>
	/// Gets a value indicating whether the resolution is the same across and down.
	/// </summary>
	public bool IsSymmetric
	{
		get
		{
			return this.Across == this.Down;
		}
	}

	/// <summary>
	/// Gets the finer of the two directions, which limits rendering.
	/// </summary>
	public int Finest
	{
		get
		{
			return Math.Max(this.Across, this.Down);
		}
	}

	/// <summary>
	/// Makes a resolution the same across and down.
	/// </summary>
	/// <param name="dpi">The dots per inch.</param>
	/// <returns>The resolution.</returns>
	public static RasterResolution Symmetric(int dpi)
	{
		return new RasterResolution(dpi, dpi);
	}

	/// <summary>
	/// Writes the resolution for messages and logs: <c>600</c>, or <c>600x1200</c>.
	/// </summary>
	/// <returns>The text.</returns>
	public override string ToString()
	{
		return this.IsSymmetric
			? this.Across.ToString(CultureInfo.InvariantCulture)
			: string.Create(CultureInfo.InvariantCulture, $"{this.Across}x{this.Down}");
	}
}
