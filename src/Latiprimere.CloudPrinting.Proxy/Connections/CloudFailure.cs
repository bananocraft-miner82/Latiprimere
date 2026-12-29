namespace Latiprimere.CloudPrinting.Proxy.Connections;

/// <summary>
/// How a request to the cloud end failed.
/// </summary>
internal enum CloudFailure
{
	/// <summary>It couldn't be reached, or gave no answer that can be read.</summary>
	Unreachable,

	/// <summary>It refuses the office: its sign-in, its address or its certificate is wrong.</summary>
	Refused,

	/// <summary>It answered, with an IPP error.</summary>
	Answered,

	/// <summary>It took too long, or a reverse proxy in between gave up on it.</summary>
	Late
}
