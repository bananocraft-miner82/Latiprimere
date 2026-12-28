namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// What a fake scanner is, and how it writes its answers: makers differ, in ways a client has to take
/// (docs/scanning-sources.md, "Differences between makers").
/// </summary>
public sealed record FakeScannerProfile
{
	/// <summary>
	/// Gets an office scanner with a glass and a feeder that does both sides, but at a lower resolution than the glass.
	/// </summary>
	public static FakeScannerProfile Office { get; } = new FakeScannerProfile
	{
		MakeAndModel  = "Latiprimere Fake Office Scanner",
		Platen        = new FakeScannerSource { Resolutions = [(75, 75), (200, 200), (300, 300), (600, 600), (1200, 1200)] },
		FeederSimplex = new FakeScannerSource { Maximum = (2551, 4500) },
		FeederDuplex  = new FakeScannerSource { Maximum = (2551, 4500) }
	};

	/// <summary>
	/// Gets the same scanner writing its answers the other way wherever makers differ: other names and namespaces,
	/// resolutions that aren't square, colons in its scans' addresses, and counts left out.
	/// </summary>
	public static FakeScannerProfile Different { get; } = FakeScannerProfile.Office with
	{
		MakeAndModel            = "Latiprimere Fake Different Scanner",
		Version                 = "2.62",
		Platen                  = new FakeScannerSource { ColorModes = ["BlackAndWhite1", "Grayscale8", "RGB24"], Resolutions = [(200, 100), (200, 200), (300, 300), (200, 400), (600, 600)] },
		IntentElement           = "SupportedIntent",
		HasPwgContentTypes      = true,
		HasUuidJobs             = true,
		ReportsImagesToTransfer = false
	};

	/// <summary>Gets a home scanner with only a glass.</summary>
	public static FakeScannerProfile GlassOnly { get; } = new FakeScannerProfile
	{
		MakeAndModel = "Latiprimere Fake Home Scanner",
		Platen       = new FakeScannerSource()
	};

	/// <summary>Gets the version of eSCL it says it speaks.</summary>
	public string Version { get; init; } = "2.63";

	/// <summary>Gets its make and model.</summary>
	public required string MakeAndModel { get; init; }

	/// <summary>Gets what its glass does, or <see langword="null"/> for none.</summary>
	public FakeScannerSource? Platen { get; init; }

	/// <summary>Gets what its feeder does with one side, or <see langword="null"/> for no feeder.</summary>
	public FakeScannerSource? FeederSimplex { get; init; }

	/// <summary>Gets what its feeder does with both sides, or <see langword="null"/> if it can't.</summary>
	public FakeScannerSource? FeederDuplex { get; init; }

	/// <summary>Gets how many sheets its feeder holds.</summary>
	public int FeederCapacity { get; init; } = 50;

	/// <summary>Gets the name of the element for an intent: <c>Intent</c>, or <c>SupportedIntent</c> for a Kyocera.</summary>
	public string IntentElement { get; init; } = "Intent";

	/// <summary>Gets a value indicating whether <c>ContentType</c> is in the PWG's namespace, as an HP's is, rather than
	/// HP's, as a Canon's is.</summary>
	public bool HasPwgContentTypes { get; init; }

	/// <summary>Gets a value indicating whether a scan's address has a <c>urn:uuid:</c>, as a Kyocera's, not a number.</summary>
	public bool HasUuidJobs { get; init; }

	/// <summary>Gets a value indicating whether its status gives <c>ImagesToTransfer</c>.</summary>
	public bool ReportsImagesToTransfer { get; init; } = true;
}
