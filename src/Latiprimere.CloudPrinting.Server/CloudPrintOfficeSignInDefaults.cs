namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// The names used by the sign-in for offices that this package includes.
/// </summary>
public static class CloudPrintOfficeSignInDefaults
{
	/// <summary>
	/// The authentication scheme's name.
	/// </summary>
	public const string AuthenticationScheme = "LatiprimereOffice";

	/// <summary>
	/// The name of the authorisation policy that lets in only offices signed in with that scheme.
	/// </summary>
	public const string PolicyName = "LatiprimereOffice";

	/// <summary>
	/// The type of the claim that names the office.
	/// </summary>
	public const string OfficeClaimType = "latiprimere:office";
}
