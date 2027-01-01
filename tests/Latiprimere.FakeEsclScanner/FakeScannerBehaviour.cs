namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// What a fake scanner does while it runs. Every property can be changed at any time, and applies from the next request
/// on.
/// </summary>
public sealed class FakeScannerBehaviour
{
	/// <summary>Gets or sets how many sheets are in the feeder. Each sheet scanned leaves it.</summary>
	public int SheetsInFeeder { get; set; }

	/// <summary>Gets or sets how many of the next scans asked for are turned away as busy, each counting down by one.</summary>
	public int BusyScans { get; set; }

	/// <summary>Gets or sets how many times each page is answered with 503 before it is ready, as slow scanners do.</summary>
	public int NotReadyAnswersPerPage { get; set; }

	/// <summary>Gets or sets how long it waits before answering each request.</summary>
	public TimeSpan ResponseDelay { get; set; }

	/// <summary>
	/// Gets or sets how many pages come through before paper jams, or <see langword="null"/> for no jam. The scanner is
	/// stopped from then on, until this is cleared.
	/// </summary>
	public int? JamsAfterPages { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether a scan from an empty feeder stops it, as a Canon TS7500i
	/// (docs/scanning-sources.md, source F): it starts the scan, sends a page of 0 bytes, and is stopped from then on.
	/// Otherwise such a scan just has no pages.
	/// </summary>
	public bool StopsOnEmptyFeeder { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether it is stopped until someone clears it at its panel. It then reports
	/// <c>ScannerAdfJam</c>, and answers a scan asked for with 201 and the address of a scan it gives up at once, as a
	/// Canon TS7500i does.
	/// </summary>
	public bool IsStopped { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether it answers 503 to a scan asked for while it is stopped, as when it is
	/// busy, rather than losing it. An HP ENVY 5540 with a fault in its scan unit does.
	/// </summary>
	public bool SaysBusyWhenStopped { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether it answers 201 to a scan asked for while another is going on, with the
	/// address of one it gives up at once, rather than saying it is busy. A Canon TS7500i does.
	/// </summary>
	public bool LosesScansWhenBusy { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether it sends the start of a page, then nothing, keeping the connection open.
	/// </summary>
	public bool StallsInPage { get; set; }

	/// <summary>Gets or sets a value indicating whether it closes the connection halfway through a page.</summary>
	public bool DropsConnectionInPage { get; set; }

	/// <summary>Gets or sets a value indicating whether a page never ends.</summary>
	public bool SendsEndlessPage { get; set; }

	/// <summary>
	/// Gets or sets the address given for a new scan, in <c>Location</c>, in place of its own: another host's, for one.
	/// </summary>
	public string? JobLocation { get; set; }

	/// <summary>Gets or sets a value indicating whether <c>Location</c> is only a path, without its scheme and host.</summary>
	public bool HasRelativeJobLocation { get; set; }

	/// <summary>Gets or sets the capabilities to answer with, in place of its own: hostile or damaged XML, for one.</summary>
	public string? CapabilitiesXml { get; set; }

	/// <summary>Gets or sets the status to answer with, in place of its own.</summary>
	public string? StatusXml { get; set; }

	/// <summary>Gets the answers that are guesses.</summary>
	public FakeScannerGuesses Guesses { get; } = new FakeScannerGuesses();
}
