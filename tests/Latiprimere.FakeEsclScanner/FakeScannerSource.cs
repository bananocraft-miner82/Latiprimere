namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// What a fake scanner does from one place, as its capabilities list it: the glass, or the feeder for one side or both.
/// </summary>
public sealed record FakeScannerSource
{
	/// <summary>Gets the narrowest and shortest area, in 300ths of an inch.</summary>
	public (int Width, int Height) Minimum { get; init; } = (118, 118);

	/// <summary>Gets the widest and longest area, in 300ths of an inch. A little over A4 by default.</summary>
	public (int Width, int Height) Maximum { get; init; } = (2551, 3508);

	/// <summary>Gets the colour modes.</summary>
	public IReadOnlyList<string> ColorModes { get; init; } = ["Grayscale8", "RGB24"];

	/// <summary>Gets the formats, as MIME types.</summary>
	public IReadOnlyList<string> Formats { get; init; } = ["image/jpeg", "application/pdf"];

	/// <summary>Gets the resolutions in dots per inch, across the page and down it.</summary>
	public IReadOnlyList<(int X, int Y)> Resolutions { get; init; } = [(75, 75), (200, 200), (300, 300)];
}
