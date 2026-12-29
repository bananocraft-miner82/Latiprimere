using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Latiprimere.CloudPrinting.Server.Hosting;

/// <summary>
/// Signs offices in with their name and secret.
/// </summary>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "ASP.NET Core creates it for each request.")]
internal sealed class OfficeSignInHandler : BasicSignInHandler
{
	private readonly ICloudPrintOfficeDirectory directory;  // Which offices there are

	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeSignInHandler"/> class.
	/// </summary>
	/// <param name="options">The scheme's options.</param>
	/// <param name="loggerFactory">The application's logger factory.</param>
	/// <param name="encoder">Encodes URLs, for the base class.</param>
	/// <param name="directory">Which offices there are.</param>
	/// <param name="delay">Holds refusals back.</param>
	/// <param name="settings">The server's settings.</param>
	public OfficeSignInHandler
	(
		IOptionsMonitor<AuthenticationSchemeOptions> options,
		ILoggerFactory                               loggerFactory,
		UrlEncoder                                   encoder,
		ICloudPrintOfficeDirectory                   directory,
		SignInDelay                                  delay,
		CloudPrintServerOptions                      settings
	)
		: base(options, loggerFactory, encoder, delay, settings)
	{
		this.directory = directory;
	}

	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<Claim>?> SignInAsync(string name, string secret, CancellationToken cancellationToken)
	{
		if (CloudNames.Normalize(name) is not { } officeId)
		{
			return null;
		}

		CloudPrintOffice? office = await this.directory.FindOfficeAsync(officeId, cancellationToken).ConfigureAwait(false);

		return CloudPrintSecret.Matches(secret, office?.SecretHashes ?? []) ? [new Claim(this.Settings.OfficeClaimType, officeId)] : null;
	}
}
