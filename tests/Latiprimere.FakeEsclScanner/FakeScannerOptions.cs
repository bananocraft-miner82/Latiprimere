using System.Net;

namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// How a fake scanner is set up when it starts. What it does while running is in <see cref="FakeScannerBehaviour"/>.
/// </summary>
public sealed class FakeScannerOptions
{
	/// <summary>Gets what it is. Defaults to <see cref="FakeScannerProfile.Office"/>.</summary>
	public FakeScannerProfile Profile { get; init; } = FakeScannerProfile.Office;

	/// <summary>Gets the port of <c>127.0.0.1</c> to listen on, or 0 for any free port.</summary>
	public int Port { get; init; }

	/// <summary>Gets its path, as it would announce in <c>rs</c>. Defaults to <c>/eSCL</c>, as scanners use.</summary>
	public string Path { get; init; } = "/eSCL";

	/// <summary>
	/// Gets a value indicating whether it only takes encrypted connections, with a self-signed certificate made when it
	/// starts.
	/// </summary>
	public bool UseTls { get; init; }

	/// <summary>
	/// Gets the user name and password it requires for every request, with HTTP Basic authentication, or
	/// <see langword="null"/> for none. That scanners ask this way is a guess.
	/// </summary>
	public NetworkCredential? RequiredCredentials { get; init; }

	/// <summary>Gets an action called with each request once it is answered, for showing requests as they arrive.</summary>
	public Action<RecordedScanRequest>? RequestRecorded { get; init; }
}
