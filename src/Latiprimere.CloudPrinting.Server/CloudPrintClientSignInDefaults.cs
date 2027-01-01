namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// The names used by the sign-in for clients that this package includes.
/// </summary>
public static class CloudPrintClientSignInDefaults
{
	/// <summary>
	/// The authentication scheme's name.
	/// </summary>
	public const string AuthenticationScheme = "LatiprimereClient";

	/// <summary>
	/// The name of the authorisation policy that lets in only clients signed in with that scheme.
	/// </summary>
	public const string PolicyName = "LatiprimereClient";

	/// <summary>
	/// The type of the claim that names the client.
	/// </summary>
	public const string ClientClaimType = "latiprimere:client";

	/// <summary>
	/// The type of the claims that each name a printer the client can use, or an office for all of its printers.
	/// </summary>
	public const string PrinterClaimType = "latiprimere:printer";
}
