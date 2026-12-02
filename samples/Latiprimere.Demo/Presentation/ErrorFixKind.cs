namespace Latiprimere.Demo.Presentation;

/// <summary>
/// What the user can do about an error, from the error itself (ADR 0068, "Errors" and "DA-5 in detail").
/// </summary>
internal enum ErrorFixKind
{
	/// <summary>Trust a printer's certificate, from a <see cref="PrintCertificateException"/>.</summary>
	TrustCertificate,

	/// <summary>Trust a CUPS server's certificate, which the demo's own check refused.</summary>
	TrustCupsCertificate,

	/// <summary>Give a user name and password, after a <see cref="PrintAuthenticationException"/>.</summary>
	SignIn,
}
