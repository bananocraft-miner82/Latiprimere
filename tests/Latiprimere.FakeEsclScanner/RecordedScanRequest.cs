namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// A request the fake scanner received, and how it answered.
/// </summary>
public sealed record RecordedScanRequest
{
	/// <summary>Gets the HTTP method.</summary>
	public required string Method { get; init; }

	/// <summary>Gets the path, as sent.</summary>
	public required string Path { get; init; }

	/// <summary>Gets the body; empty if there is none.</summary>
	public required string Body { get; init; }

	/// <summary>Gets the settings, for a scan asked for, or <see langword="null"/>.</summary>
	public FakeScanSettings? Settings { get; init; }

	/// <summary>Gets a value indicating whether it carried credentials.</summary>
	public bool HasAuthorization { get; init; }

	/// <summary>Gets the HTTP status answered.</summary>
	public required int HttpStatus { get; init; }
}
