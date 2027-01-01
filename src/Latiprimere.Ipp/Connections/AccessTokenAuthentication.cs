using System.Buffers;
using System.Collections.Concurrent;
using Latiprimere.Ipp.Resources;

namespace Latiprimere.Ipp.Connections;

/// <summary>
/// OAuth access tokens, as <see cref="IppConnectionHandler"/> sends them: asked of the application with every request,
/// for the printers it named, and no others (ADR 0094).
/// </summary>
/// <remarks>
/// A printer found on the network gets none, unless the application named its address too: anyone can announce a
/// printer, and a bearer token can be used by whoever holds it. Tokens aren't kept here, so the application's cache
/// decides how long one is used.
/// </remarks>
internal sealed class AccessTokenAuthentication
{
	/// <summary>The HTTP authentication scheme (RFC 6750).</summary>
	internal const string Scheme = "Bearer";

	/// <summary>
	/// The characters a bearer token can have (RFC 6750, section 2.1). Anything else, such as a line break, could
	/// add to the request's headers.
	/// </summary>
	private static readonly SearchValues<char> TokenCharacters =
		SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~+/=");

	private readonly Func<IppAccessTokenRequest, CancellationToken, ValueTask<string?>> provider; // The application's
	private readonly ILookup<string, Uri> printers;                                               // By host and port
	private readonly ConcurrentDictionary<Uri, AccessTokenState> states = new();                  // By printer

	/// <summary>
	/// Initialises a new instance of the <see cref="AccessTokenAuthentication"/> class.
	/// </summary>
	/// <param name="provider">Gives a token for a printer, or <see langword="null"/> for none.</param>
	/// <param name="printerUris">The printers tokens may go to.</param>
	/// <exception cref="ArgumentNullException"><paramref name="provider"/> or <paramref name="printerUris"/> is
	/// <see langword="null"/>.</exception>
	public AccessTokenAuthentication(Func<IppAccessTokenRequest, CancellationToken, ValueTask<string?>> provider, IEnumerable<Uri> printerUris)
	{
		ArgumentNullException.ThrowIfNull(provider);
		ArgumentNullException.ThrowIfNull(printerUris);

		this.provider = provider;
		this.printers = printerUris
			.Where(IppConnectionSecurity.IsPrinterCredentialsUri)
			.ToLookup(IppConnectionSecurity.ToHostPort, StringComparer.Ordinal);
	}

	/// <summary>
	/// Checks whether tokens may go to an address: one the application named, by host and port.
	/// </summary>
	/// <param name="uri">The printer's or the request's URI.</param>
	/// <returns>Whether they may.</returns>
	public bool Covers(Uri uri)
	{
		return this.printers.Contains(IppConnectionSecurity.ToHostPort(uri));
	}

	/// <summary>
	/// Asks the application for a token for a request.
	/// </summary>
	/// <param name="requestUri">The request's URI, one <see cref="Covers"/> accepts.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The token, or <see langword="null"/> when the application gives none.</returns>
	/// <exception cref="AccessTokenException">The provider failed, or its token can't be sent.</exception>
	/// <exception cref="OperationCanceledException">The request was cancelled.</exception>
	public async Task<string?> GetTokenAsync(Uri requestUri, CancellationToken cancellationToken)
	{
		Uri printer = this.FindPrinter(requestUri);
		IppAccessTokenRequest request = new IppAccessTokenRequest(printer, this.GetState(printer) == AccessTokenState.Refused);
		string? token;

		try
		{
			token = await this.provider(request, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
		{
			throw new AccessTokenException(ExceptionMessages.FormatIppAccessTokenProviderFailed, requestUri.ToString(), exception);
		}

		if (token is null)
		{
			this.states[printer] = AccessTokenState.NotGiven;

			return null;
		}

		// Without the token in the message, as it may be nearly right
		if (token.Length == 0 || token.AsSpan().ContainsAnyExcept(AccessTokenAuthentication.TokenCharacters))
		{
			throw new AccessTokenException(ExceptionMessages.FormatIppAccessTokenInvalid, requestUri.ToString(), innerException: null);
		}

		this.states[printer] = AccessTokenState.Given;

		return token;
	}

	/// <summary>
	/// Notes that a printer refused the token it was sent, so the application is told when it is next asked.
	/// </summary>
	/// <param name="uri">The printer's URI.</param>
	/// <returns>Whether it had been sent one.</returns>
	public bool MarkRefused(Uri uri)
	{
		if (this.GetLastState(uri) is not (AccessTokenState.Given or AccessTokenState.Refused))
		{
			return false;
		}

		this.states[this.FindPrinter(uri)] = AccessTokenState.Refused;

		return true;
	}

	/// <summary>
	/// Gets what became of the last token asked for, for a printer.
	/// </summary>
	/// <param name="uri">The printer's URI.</param>
	/// <returns>The state; <see cref="AccessTokenState.NotAsked"/> for a printer the application didn't name.</returns>
	public AccessTokenState GetLastState(Uri uri)
	{
		return this.Covers(uri) ? this.GetState(this.FindPrinter(uri)) : AccessTokenState.NotAsked;
	}

	/// <summary>
	/// Gets what became of the last token asked for.
	/// </summary>
	/// <param name="printer">The printer, as the application named it.</param>
	/// <returns>The state.</returns>
	private AccessTokenState GetState(Uri printer)
	{
		return this.states.GetValueOrDefault(printer, AccessTokenState.NotAsked);
	}

	/// <summary>
	/// Finds the printer the application named that a request is for: the one at its path, or else the first at its
	/// host and port, as for a print server's own address.
	/// </summary>
	/// <param name="uri">The request's URI.</param>
	/// <returns>The printer's URI, as the application gave it.</returns>
	private Uri FindPrinter(Uri uri)
	{
		IEnumerable<Uri> candidates = this.printers[IppConnectionSecurity.ToHostPort(uri)];

		return candidates.FirstOrDefault(printer => string.Equals(printer.AbsolutePath, uri.AbsolutePath, StringComparison.Ordinal))
			?? candidates.First();
	}
}
