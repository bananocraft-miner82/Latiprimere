namespace Latiprimere.Scanning.Escl.Protocol;

/// <summary>
/// What a scanner can do from one place, with its sizes as it gives them.
/// </summary>
internal sealed record EsclSource
{
	/// <summary>The unit sizes are given in, whatever the resolution: 300ths of an inch.</summary>
	private const double UnitsPerMillimeter = 300 / 25.4;

	/// <summary>Gets the narrowest and widest area, in 300ths of an inch.</summary>
	public required (int Minimum, int Maximum) Width { get; init; }

	/// <summary>Gets the shortest and longest area, in 300ths of an inch.</summary>
	public required (int Minimum, int Maximum) Height { get; init; }

	/// <summary>Gets it as an application sees it.</summary>
	public required ScanSourceCapabilities Capabilities { get; init; }

	/// <summary>
	/// Turns 300ths of an inch into millimetres.
	/// </summary>
	/// <param name="units">The length.</param>
	/// <returns>The millimetres.</returns>
	internal static double ToMillimeters(int units)
	{
		return units / EsclSource.UnitsPerMillimeter;
	}

	/// <summary>
	/// Turns millimetres into 300ths of an inch, held to what the scanner takes: a size may be up to a millimetre over
	/// and still fit (<see cref="ScanSourceCapabilities.Fits"/>), but a scanner can refuse one dot too many.
	/// </summary>
	/// <param name="millimeters">The length.</param>
	/// <param name="range">The least and most it takes.</param>
	/// <returns>The length.</returns>
	internal static int ToUnits(double millimeters, (int Minimum, int Maximum) range)
	{
		return (int)Math.Clamp(Math.Round(millimeters * EsclSource.UnitsPerMillimeter), range.Minimum, range.Maximum);
	}
}
