using System.Collections.Concurrent;
using Latiprimere.Ipp;
using Latiprimere.Ipp.Connections;
using Latiprimere.Ipp.Discovery;
using Latiprimere.Windows.Resources;
using Latiprimere.Windows.Spooler;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.Windows.DirectIpp;

/// <summary>
/// Sends PDF jobs for Windows queues straight to their printers over IPP, when the queue's IPP URI is known exactly
/// (ADR 0027), or its WSD port's printer UUID matches a printer announced over mDNS (ADR 0036).
/// </summary>
internal sealed class WindowsIppRoute : IDisposable
{
	/// <summary>The prefix of a Windows printer name on a print server.</summary>
	private const string PrintServerPrefix = @"\\";

	/// <summary>How long a UUID that no printer announced isn't searched for again.</summary>
	internal static readonly TimeSpan UnmatchedRetryAfter = TimeSpan.FromMinutes(5);

	private readonly Dictionary<string, Uri> configuredUris; // From WindowsOptions.IppPrinterUris, by queue name
	private readonly IIppPrinterDiscovery? discovery;        // Finds printers by UUID; null turns matching off
	private readonly ILogger logger;                         // Where to log a failed search
	private readonly ConcurrentDictionary<string, DiscoveredIppPrinter> matched =
		new ConcurrentDictionary<string, DiscoveredIppPrinter>(StringComparer.Ordinal); // Printers found by UUID, by UUID
	private readonly ConcurrentDictionary<string, DateTimeOffset> unmatchedUntil =
		new ConcurrentDictionary<string, DateTimeOffset>(StringComparer.Ordinal); // UUIDs not found, until when
	private readonly ConcurrentDictionary<string, bool> reachedOverIpps =
		new ConcurrentDictionary<string, bool>(StringComparer.Ordinal); // UUIDs of printers reached over IPPS (ADR 0058)

	/// <summary>
	/// Initialises a new instance of the <see cref="WindowsIppRoute"/> class.
	/// </summary>
	/// <param name="context">The IPP client and settings routed jobs use. The route disposes its client.</param>
	/// <param name="configuredUris">IPP URIs for queue names, from <see cref="WindowsOptions.IppPrinterUris"/>.</param>
	/// <param name="discovery">Finds the printers of WSD queues by UUID over mDNS, or <see langword="null"/> to use
	/// only exactly known URIs.</param>
	/// <param name="logger">Where to log a failed search, or <see langword="null"/>.</param>
	/// <exception cref="ArgumentException">A configured URI isn't an absolute <c>ipp</c>, <c>ipps</c>, <c>http</c>
	/// or <c>https</c> URI.</exception>
	public WindowsIppRoute
	(
		IppPrintContext                          context,
		IEnumerable<KeyValuePair<string, Uri>>   configuredUris,
		IIppPrinterDiscovery?                    discovery = null,
		ILogger?                                 logger = null
	)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(configuredUris);

		this.Context = context;
		Dictionary<string, Uri> uris = new Dictionary<string, Uri>(StringComparer.OrdinalIgnoreCase);

		foreach (KeyValuePair<string, Uri> configured in configuredUris)
		{
			uris[configured.Key] = WindowsIppRoute.ToIppUri(configured.Value)
				?? throw new ArgumentException
				(
					ExceptionMessages.FormatIppPrinterUriInvalid(configured.Key, configured.Value),
					nameof(configuredUris)
				);
		}

		this.configuredUris = uris;
		this.discovery = discovery;
		this.logger = logger ?? NullLogger.Instance;
	}

	/// <summary>
	/// Gets how long to search the network for a WSD queue's printer. The search stops as soon as it answers.
	/// </summary>
	internal TimeSpan DiscoveryTimeout { get; init; } = IppNetworkOptions.DefaultDiscoveryDuration;

	/// <summary>
	/// Gets the IPP client and settings routed jobs use.
	/// </summary>
	public IppPrintContext Context { get; }

	/// <summary>
	/// Gets how the client protects requests: the certificates it trusts and the credentials it sends, and over what
	/// (ADR 0042). Plain connections without credentials unless set.
	/// </summary>
	public IppConnectionSecurity Security { get; init; } = IppConnectionSecurity.None;

	/// <summary>
	/// Gets a value indicating whether a WSD queue's printer that announces an IPPS address is reached there first, as
	/// when certificates beyond the system's are trusted (decision D4 of the Phase 3 plan).
	/// </summary>
	public bool PrefersIpps { get; init; }

	/// <summary>
	/// Gets a value indicating whether a WSD queue's printer found by UUID is sent jobs only over IPPS, so only one
	/// whose certificate is trusted or pinned is used (<see cref="WindowsOptions.RequireIppsForWsdPrinters"/>).
	/// </summary>
	public bool RequiresIppsForWsdPrinters { get; init; }

	/// <summary>
	/// Gets a value indicating whether a WSD queue's printer reached over IPPS before may be reached over plain IPP
	/// again, when its IPPS address stops working (<see cref="WindowsOptions.IppAllowPlainIppAfterIpps"/>).
	/// </summary>
	public bool AllowsPlainIppAfterIpps { get; init; }

	/// <summary>
	/// Finds the IPP URI of a queue: configured for its name, or its port's name when that is the printer's URL.
	/// </summary>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="portName">The queue's port name, or <see langword="null"/> if not known.</param>
	/// <returns>The URI, or <see langword="null"/> if the queue's printer can't be reached directly.</returns>
	/// <remarks>
	/// Nothing is guessed: hosts behind TCP/IP or WSD ports aren't probed. A queue on a print server is never routed,
	/// as its printer may not be reachable from this computer.
	/// </remarks>
	public Uri? FindPrinterUri(string printerName, string? portName)
	{
		ArgumentNullException.ThrowIfNull(printerName);

		if (printerName.StartsWith(WindowsIppRoute.PrintServerPrefix, StringComparison.Ordinal))
		{
			return null;
		}

		if (this.configuredUris.TryGetValue(printerName, out Uri? configured))
		{
			return configured;
		}

		// A queue added by URL is named after it, through the Internet Port or IPP port monitor
		return portName is not null && Uri.TryCreate(portName, UriKind.Absolute, out Uri? portUri)
			? WindowsIppRoute.ToIppUri(portUri)
			: null;
	}

	/// <summary>
	/// Finds where a queue's PDF jobs can go over IPP: its exactly known URI, or else, for a WSD queue, the printer
	/// announcing the UUID its port records.
	/// </summary>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="portName">The queue's port name, or <see langword="null"/> if not known.</param>
	/// <param name="spool">Reads the WSD port's printer UUID.</param>
	/// <param name="cancellationToken">A token to cancel the search.</param>
	/// <returns>The target, or <see langword="null"/> if the queue's printer can't be reached directly.</returns>
	/// <remarks>
	/// Only a printer that announced the queue's UUID is contacted, so nothing is guessed (ADR 0024). A UUID found is
	/// remembered until <see cref="ForgetMatch"/>; one not found isn't searched for again for
	/// <see cref="UnmatchedRetryAfter"/>, so a queue whose printer doesn't speak IPP costs one search, not one a job.
	/// </remarks>
	public async Task<WindowsIppTarget?> FindTargetAsync(string printerName, string? portName, IWinSpool spool, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(printerName);
		ArgumentNullException.ThrowIfNull(spool);

		Uri? exact = this.FindPrinterUri(printerName, portName);

		if (exact is not null)
		{
			return new WindowsIppTarget { PrinterUri = exact };
		}

		if (this.discovery is null || portName is null || printerName.StartsWith(WindowsIppRoute.PrintServerPrefix, StringComparison.Ordinal))
		{
			return null;
		}

		string? uuid = DnsSdServiceMapper.NormalizeUuid(spool.GetWsdPrinterUuid(portName));

		if (uuid is null)
		{
			return null;
		}

		DiscoveredIppPrinter? found = await this.FindByUuidAsync(uuid, cancellationToken).ConfigureAwait(false);

		if (found is null)
		{
			return null;
		}

		// Only over IPPS, with no plain IPP to fall back on: the printer's certificate, trusted or pinned, is what
		// shows it is the printer, as anyone on the network can announce its UUID
		if (this.RequiresIppsForWsdPrinters)
		{
			Uri? secure = found.PrinterUri.Scheme == "ipps" ? found.PrinterUri : found.SecureUri;

			if (secure is null)
			{
				WindowsLog.IppPrinterHasNoSecureAddress(this.logger, printerName, found.PrinterUri);

				return null;
			}

			return new WindowsIppTarget { PrinterUri = secure, Uuid = uuid };
		}

		// Once reached over IPPS, never over plain IPP again, while trust beyond the system's is configured: a device
		// that blocks its IPPS port, answers there with another certificate, or announces it without one could
		// otherwise force its jobs onto plain IPP. They go through the queue instead (ADR 0058, amended)
		bool staysOnIpps = this.PrefersIpps && !this.AllowsPlainIppAfterIpps && this.reachedOverIpps.ContainsKey(uuid);
		Uri? secureUri = found.PrinterUri.Scheme == "ipps" ? found.PrinterUri : found.SecureUri;

		if (staysOnIpps)
		{
			if (secureUri is null)
			{
				WindowsLog.IppPrinterLostSecureAddress(this.logger, printerName, found.PrinterUri);

				return null;
			}

			return new WindowsIppTarget { PrinterUri = secureUri, Uuid = uuid };
		}

		// Over IPPS first when trusted; plain IPP if its encrypted connection can't be opened (ADR 0037)
		return this.PrefersIpps && found.SecureUri is not null
			? new WindowsIppTarget { PrinterUri = found.SecureUri, FallbackUri = found.PrinterUri, Uuid = uuid }
			: new WindowsIppTarget { PrinterUri = found.PrinterUri, Uuid = uuid };
	}

	/// <summary>
	/// Remembers that the printer with a UUID was reached over IPPS with a trusted certificate, so it isn't reached
	/// over plain IPP again while trust beyond the system's is configured (ADR 0058, amended). Kept while the print
	/// system lives; the UUIDs come from the spooler's own ports, so there are no more of them than WSD queues.
	/// </summary>
	/// <param name="uuid">The printer's UUID, as normalised.</param>
	public void RememberReachedOverIpps(string uuid)
	{
		ArgumentNullException.ThrowIfNull(uuid);

		this.reachedOverIpps.TryAdd(uuid, true);
	}

	/// <summary>
	/// Checks whether a queue can have an IPP printer to send to, without searching for it: a URI configured or named
	/// by its port, or, for a WSD queue, a UUID to search for.
	/// </summary>
	/// <param name="printerName">The spooler's name for the queue.</param>
	/// <param name="portName">The queue's port name, or <see langword="null"/> if not known.</param>
	/// <param name="spool">The spooler, which records a WSD port's UUID.</param>
	/// <returns>Whether <see cref="FindTargetAsync"/> could find one.</returns>
	public bool MayHaveTarget(string printerName, string? portName, IWinSpool spool)
	{
		ArgumentNullException.ThrowIfNull(printerName);
		ArgumentNullException.ThrowIfNull(spool);

		if (this.FindPrinterUri(printerName, portName) is not null)
		{
			return true;
		}

		return this.discovery is not null
			&& portName is not null
			&& !printerName.StartsWith(WindowsIppRoute.PrintServerPrefix, StringComparison.Ordinal)
			&& DnsSdServiceMapper.NormalizeUuid(spool.GetWsdPrinterUuid(portName)) is not null;
	}

	/// <summary>
	/// Forgets where the printer with a UUID was found, because it didn't answer there, or another printer did, so
	/// the next job searches for it again.
	/// </summary>
	/// <param name="uuid">The normalised UUID.</param>
	public void ForgetMatch(string uuid)
	{
		ArgumentNullException.ThrowIfNull(uuid);

		this.matched.TryRemove(uuid, out _);
	}

	/// <summary>
	/// Releases the IPP client's connections.
	/// </summary>
	public void Dispose()
	{
		(this.Context.Client as IDisposable)?.Dispose();
	}

	/// <summary>
	/// Turns a printer URL into an IPP URI: <c>http</c> becomes <c>ipp</c> and <c>https</c> becomes <c>ipps</c>,
	/// keeping the port, which for those schemes is 80 or 443 when not given.
	/// </summary>
	/// <param name="uri">The URL.</param>
	/// <returns>The IPP URI, or <see langword="null"/> if the URL isn't absolute or has another scheme.</returns>
	internal static Uri? ToIppUri(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		if (!uri.IsAbsoluteUri || string.IsNullOrEmpty(uri.Host))
		{
			return null;
		}

		string? scheme = uri.Scheme switch
		{
			"ipp" or "http"   => "ipp",
			"ipps" or "https" => "ipps",
			_                 => null,
		};

		if (scheme is null)
		{
			return null;
		}

		// .NET knows http's and https's default ports but not ipp's, so an http URL without a port must keep 80
		UriBuilder builder = new UriBuilder(uri) { Scheme = scheme, Port = uri.Port };

		return builder.Uri;
	}

	/// <summary>
	/// Finds the printer announcing a UUID, from what was remembered or by searching the network.
	/// </summary>
	/// <param name="uuid">The normalised UUID.</param>
	/// <param name="cancellationToken">A token to cancel the search.</param>
	/// <returns>The printer, or <see langword="null"/> if it wasn't found, now or recently.</returns>
	private async Task<DiscoveredIppPrinter?> FindByUuidAsync(string uuid, CancellationToken cancellationToken)
	{
		if (this.matched.TryGetValue(uuid, out DiscoveredIppPrinter? known))
		{
			return known;
		}

		DateTimeOffset now = this.Context.TimeProvider.GetUtcNow();

		if (this.unmatchedUntil.TryGetValue(uuid, out DateTimeOffset until) && now < until)
		{
			return null;
		}

		DiscoveredIppPrinter? found;

		try
		{
			UuidSearchResult result = await this.discovery!.FindByUuidAsync(uuid, this.DiscoveryTimeout, cancellationToken).ConfigureAwait(false);
			found = result.Printer;

			// Anyone on the network can announce a UUID, so one claimed by more than one host isn't trusted to any:
			// the driver prints, and the UUID isn't searched for again until the wait is over
			if (result.IsDisputed)
			{
				WindowsLog.IppPrinterUuidDisputed(this.logger, uuid, string.Join(", ", result.Hosts));
				found = null;
			}
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// Multicast unavailable, for one: the queue's driver prints the job instead, as before matching existed
			WindowsLog.IppPrinterSearchFailed(this.logger, exception);
			found = null;
		}

		if (found is null)
		{
			this.unmatchedUntil[uuid] = now + WindowsIppRoute.UnmatchedRetryAfter;

			return null;
		}

		this.unmatchedUntil.TryRemove(uuid, out _);
		this.matched[uuid] = found;

		return found;
	}
}
