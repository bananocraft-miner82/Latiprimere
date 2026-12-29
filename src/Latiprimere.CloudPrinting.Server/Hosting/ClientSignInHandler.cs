using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Latiprimere.CloudPrinting.Server.Hosting;

/// <summary>
/// Signs in software that prints to the cloud's printers, with its name and secret.
/// </summary>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "ASP.NET Core creates it for each request.")]
internal sealed class ClientSignInHandler : BasicSignInHandler
{
	private readonly ICloudPrintClientDirectory directory;  // Which clients there are

	/// <summary>
	/// Initialises a new instance of the <see cref="ClientSignInHandler"/> class.
	/// </summary>
	/// <param name="options">The scheme's options.</param>
	/// <param name="loggerFactory">The application's logger factory.</param>
	/// <param name="encoder">Encodes URLs, for the base class.</param>
	/// <param name="directory">Which clients there are.</param>
	/// <param name="delay">Holds refusals back.</param>
	/// <param name="settings">The server's settings.</param>
	public ClientSignInHandler
	(
		IOptionsMonitor<AuthenticationSchemeOptions> options,
		ILoggerFactory                               loggerFactory,
		UrlEncoder                                   encoder,
		ICloudPrintClientDirectory                   directory,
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
		if (!CloudNames.IsClientName(name))
		{
			return null;
		}

		CloudPrintClient? client = await this.directory.FindClientAsync(name, cancellationToken).ConfigureAwait(false);

		if (!CloudPrintSecret.Matches(secret, client?.SecretHashes ?? []) || client is null)
		{
			return null;
		}

		// The name as the application has it, as its jobs are kept under it, and a client may write it otherwise
		return
		[
			new Claim(this.Settings.ClientClaimType, client.Name),
			.. client.Printers.Select(printer => new Claim(this.Settings.PrinterClaimType, printer))
		];
	}
}
