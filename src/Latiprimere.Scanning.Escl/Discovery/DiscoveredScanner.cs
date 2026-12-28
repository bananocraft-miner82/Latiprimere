namespace Latiprimere.Scanning.Escl.Discovery;

/// <summary>
/// A scanner found on the network.
/// </summary>
internal sealed record DiscoveredScanner
{
	/// <summary>Gets the name it announces.</summary>
	public required string InstanceName { get; init; }

	/// <summary>Gets its normalised address: the plain one if it announces both.</summary>
	public required Uri ScannerUri { get; init; }

	/// <summary>Gets its HTTPS address beside a plain one, if it announces both.</summary>
	public Uri? SecureUri { get; init; }

	/// <summary>Gets its make and model, if it announces them.</summary>
	public string? MakeAndModel { get; init; }

	/// <summary>Gets where it is, if it announces that.</summary>
	public string? Location { get; init; }

	/// <summary>Gets its UUID, normalised, if it announces one.</summary>
	public string? Uuid { get; init; }
}
