using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Latiprimere.CloudPrinting.Server.Hosting;

/// <summary>
/// Signs in with a name and secret, by HTTP's Basic authentication, as IPP software does.
/// </summary>
/// <remarks>
/// A refusal is held back for a few seconds, as some IPP software tries a wrong password again at once, for as long as it
/// takes (ADR 0094, CP-2). A sign-in that succeeds is never held back.
/// </remarks>
internal abstract class BasicSignInHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
	private const string HttpScheme = "Basic";

	private readonly SignInDelay delay;  // Holds refusals back
	private bool isRefused;              // Whether this request gave a name and secret that were wrong

	/// <summary>
	/// Initialises a new instance of the <see cref="BasicSignInHandler"/> class.
	/// </summary>
	/// <param name="options">The scheme's options.</param>
	/// <param name="loggerFactory">The application's logger factory.</param>
	/// <param name="encoder">Encodes URLs, for the base class.</param>
	/// <param name="delay">Holds refusals back.</param>
	/// <param name="settings">The server's settings.</param>
	protected BasicSignInHandler
	(
		IOptionsMonitor<AuthenticationSchemeOptions> options,
		ILoggerFactory                               loggerFactory,
		UrlEncoder                                   encoder,
		SignInDelay                                  delay,
		CloudPrintServerOptions                      settings
	)
		: base(options, loggerFactory, encoder)
	{
		this.delay = delay;
		this.Settings = settings;
	}

	/// <summary>
	/// Gets the server's settings.
	/// </summary>
	protected CloudPrintServerOptions Settings { get; }

	/// <summary>
	/// Gets a value indicating whether the request came in a way that credentials may.
	/// </summary>
	private bool IsProtected
	{
		get
		{
			return this.Request.IsHttps || this.Settings.AllowHttp;
		}
	}

	/// <summary>
	/// Checks a name and secret. It does the same for a name there isn't, so how long it takes doesn't say which there are.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <param name="secret">The secret.</param>
	/// <param name="cancellationToken">Cancelled when whoever signs in has gone.</param>
	/// <returns>What is known of whoever signed in, or <see langword="null"/> if the name or secret isn't right.</returns>
	protected abstract Task<IReadOnlyList<Claim>?> SignInAsync(string name, string secret, CancellationToken cancellationToken);

	/// <inheritdoc/>
	protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
	{
		if (!this.IsProtected
			|| !AuthenticationHeaderValue.TryParse(this.Request.Headers.Authorization, out AuthenticationHeaderValue? header)
			|| !header.Scheme.Equals(BasicSignInHandler.HttpScheme, StringComparison.OrdinalIgnoreCase))
		{
			return AuthenticateResult.NoResult();
		}

		if (BasicSignInHandler.TryRead(header.Parameter, out string? name, out string? secret)
			&& await this.SignInAsync(name, secret, this.Context.RequestAborted).ConfigureAwait(false) is { } claims)
		{
			ClaimsIdentity identity = new ClaimsIdentity(claims, this.Scheme.Name);

			return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), this.Scheme.Name));
		}

		this.isRefused = true;

		return AuthenticateResult.Fail("The name or secret isn't right.");
	}

	/// <inheritdoc/>
	protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
	{
		// Not asked for a secret, as it would be sent for anyone to read
		if (!this.IsProtected)
		{
			CloudPrintLog.NotEncrypted(this.Logger, this.Context.Connection.RemoteIpAddress);
			this.Response.StatusCode = StatusCodes.Status403Forbidden;

			return;
		}

		if (this.isRefused)
		{
			if (!await this.delay.WaitAsync(this.Context.RequestAborted).ConfigureAwait(false))
			{
				this.Response.StatusCode = StatusCodes.Status429TooManyRequests;

				return;
			}

			// Only those held back, so someone who keeps trying doesn't fill the log
			CloudPrintLog.SignInRefused(this.Logger, this.Context.Connection.RemoteIpAddress);
		}

		this.Response.StatusCode = StatusCodes.Status401Unauthorized;
		this.Response.Headers.WWWAuthenticate = "Basic realm=\"Latiprimere\", charset=\"UTF-8\"";
	}

	/// <summary>
	/// Reads Basic authentication's credentials.
	/// </summary>
	/// <param name="parameter">What follows <c>Basic</c> in the header.</param>
	/// <param name="name">The name.</param>
	/// <param name="secret">The secret.</param>
	/// <returns>Whether they can be read.</returns>
	private static bool TryRead(string? parameter, [NotNullWhen(true)] out string? name, [NotNullWhen(true)] out string? secret)
	{
		name = null;
		secret = null;

		byte[] decoded = new byte[(parameter?.Length ?? 0) + 1];

		if (parameter is null || !Convert.TryFromBase64String(parameter, decoded, out int length))
		{
			return false;
		}

		string text = Encoding.UTF8.GetString(decoded, 0, length);
		int colon = text.IndexOf(':', StringComparison.Ordinal);

		if (colon < 0)
		{
			return false;
		}

		name = text[..colon];
		secret = text[(colon + 1)..];

		return true;
	}
}
