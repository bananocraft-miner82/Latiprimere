namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// The answers no source explains yet (docs/scanning-sources.md, "Not known yet"), together here so nobody takes them
/// for what scanners do. Each is a guess, until a real scanner's answer is captured: a client mustn't rely on one
/// value, and a test that depends on one sets it itself.
/// </summary>
public sealed class FakeScannerGuesses
{
	/// <summary>Gets or sets the HTTP status for a scan asked for while another is going on. An HP ENVY 5540 answers
	/// 503; whether others do isn't known.</summary>
	public int BusyStatus { get; set; } = 503;

	/// <summary>Gets or sets the HTTP status for a scan asked for with settings it hasn't got. An HP ENVY 5540 answers
	/// 409; whether others do isn't known.</summary>
	public int RefusedSettingsStatus { get; set; } = 409;

	/// <summary>
	/// Gets or sets the HTTP status for a scan asked for from an empty feeder, or <see langword="null"/> to start it and
	/// then have no pages, with 404. What a Canon TS7500i does is known, and isn't here:
	/// <see cref="FakeScannerBehaviour.StopsOnEmptyFeeder"/>.
	/// </summary>
	public int? EmptyFeederStatus { get; set; }

	/// <summary>Gets or sets the HTTP status for the page after paper has jammed.</summary>
	public int JamStatus { get; set; } = 500;

	/// <summary>
	/// Gets or sets the feeder's state while paper is jammed or a cover is open, or <see langword="null"/> to report
	/// it as without a jam. The scanner's own state is <c>Stopped</c> either way.
	/// </summary>
	public string? StoppedFeederState { get; set; }
}
