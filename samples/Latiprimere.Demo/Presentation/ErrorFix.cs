using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// What the user can do about an error, and what the prompt that does it needs to know.
/// </summary>
/// <param name="Kind">What can be done.</param>
/// <param name="PrintSystemName">The print system of the printer that failed, such as "IPP", or null if not known.</param>
/// <param name="Fingerprint">The certificate's fingerprint, for trusting it, or null.</param>
/// <param name="PrinterUri">The printer's address, for trusting its certificate there, or null.</param>
internal sealed record ErrorFix(ErrorFixKind Kind, string? PrintSystemName, string? Fingerprint = null, Uri? PrinterUri = null)
{
	/// <summary>Gets what its button says.</summary>
	public string Label
	{
		get
		{
			return this.Kind == ErrorFixKind.SignIn ? DemoStrings.SignInButton : DemoStrings.TrustCertificateButton;
		}
	}
}
