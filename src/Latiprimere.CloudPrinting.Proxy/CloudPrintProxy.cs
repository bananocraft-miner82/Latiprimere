using System.Net;
using Latiprimere.CloudPrinting.Proxy.Connections;
using Latiprimere.CloudPrinting.Proxy.Resources;
using Latiprimere.CloudPrinting.Proxy.Sharing;
using Latiprimere.CloudPrinting.Proxy.Storage;
using Latiprimere.Outbox;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.CloudPrinting.Proxy;

/// <summary>
/// The office end of cloud printing: shares printers of an office with an application elsewhere that uses
/// <c>Latiprimere.CloudPrinting.Server</c>, collects the jobs it prints to them, prints them, and reports how they
/// went.
/// </summary>
/// <remarks>
/// <para>
/// It only makes connections, over HTTPS, so the office needs no VPN and no open port. While the cloud end can't be
/// reached it tries again by itself, and jobs collected before are printed meanwhile.
/// </para>
/// <para>
/// A job is on disk here before the cloud end is told that it was collected. A printer that is off gets it once it is
/// back, within <see cref="CloudPrintProxyOptions.RetryFor"/>. If it can't be told whether a job was printed, as after
/// a power cut while it was sent, it is reported as unknown and isn't printed again.
/// </para>
/// <para>
/// Start it with <see cref="StartAsync"/> and stop it with <see cref="StopAsync"/>, or register it with
/// <c>AddLatiprimereCloudPrintProxy</c>, which starts and stops it with the host. It can be started once.
/// </para>
/// </remarks>
public sealed class CloudPrintProxy : IAsyncDisposable, IDisposable
{
	private readonly CancellationTokenSource stopping = new CancellationTokenSource();  // Cancelled to stop
	private readonly IPrinterCatalog catalog;             // Where the office's printers are looked up
	private readonly CloudConnection connection;          // The connection to the cloud end
	private readonly PrintOutbox outbox;                  // What prints the jobs
	private readonly string directory;                    // The folder, in full
	private readonly KeyValuePair<string, string>[] printers;  // The printers shared
	private readonly HashSet<string> rawPrinters;         // Those that take raw documents
	private readonly ProxyTimings timings;                // How often things are looked at
	private readonly ILogger logger;                      // Where to log
	private readonly TimeProvider timeProvider;           // The clock
	private IReadOnlyList<PrinterSession> sessions = [];  // Sharing each printer, once started
	private Task running = Task.CompletedTask;            // Sharing them all
	private int isStarted;                                // 1 once started
	private int isDisposed;                               // 1 once disposed

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintProxy"/> class. Nothing is connected, read or written
	/// until it is started.
	/// </summary>
	/// <param name="catalog">Where the office's printers are looked up.</param>
	/// <param name="options">Where the cloud end is, how to sign in, and what to share; copied.</param>
	/// <param name="loggerFactory">Where to log, or <see langword="null"/> for nowhere.</param>
	/// <param name="timeProvider">The clock, or <see langword="null"/> for the system's.</param>
	/// <exception cref="ArgumentException">An option is missing or can't be used.</exception>
	public CloudPrintProxy(IPrinterCatalog catalog, CloudPrintProxyOptions options, ILoggerFactory? loggerFactory = null, TimeProvider? timeProvider = null)
		: this(catalog, options, loggerFactory, timeProvider, new ProxyTimings())
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintProxy"/> class, looking at things as often as is given.
	/// </summary>
	/// <param name="catalog">Where the office's printers are looked up.</param>
	/// <param name="options">Where the cloud end is, how to sign in, and what to share; copied.</param>
	/// <param name="loggerFactory">Where to log, or <see langword="null"/> for nowhere.</param>
	/// <param name="timeProvider">The clock, or <see langword="null"/> for the system's.</param>
	/// <param name="timings">How often things are looked at.</param>
	internal CloudPrintProxy(IPrinterCatalog catalog, CloudPrintProxyOptions options, ILoggerFactory? loggerFactory, TimeProvider? timeProvider, ProxyTimings timings)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		CloudPrintProxy.Validate(options);

		this.catalog = catalog;
		this.directory = Path.GetFullPath(options.Directory);
		this.printers = [.. options.Printers];
		this.rawPrinters = options.RawPrinters.ToHashSet(StringComparer.Ordinal);
		this.timings = timings;
		this.timeProvider = timeProvider ?? TimeProvider.System;
		this.logger = loggerFactory?.CreateLogger(CloudPrintProxyLog.Category) ?? NullLogger.Instance;
		this.connection = new CloudConnection(options);

		this.outbox = new PrintOutbox
		(
			catalog,
			new PrintOutboxOptions { Directory = Path.Combine(this.directory, "outbox"), RetryFor = options.RetryFor },
			loggerFactory,
			this.timeProvider
		);
	}

	/// <summary>
	/// Starts sharing the printers, and goes on with the jobs collected before. It returns before they are connected;
	/// <see cref="GetPrinters"/> tells when they are.
	/// </summary>
	/// <param name="cancellationToken">A token to stop starting.</param>
	/// <returns>A task that completes once started.</returns>
	/// <exception cref="IOException">Another proxy has the folder, or it can't be read or written.</exception>
	/// <exception cref="InvalidOperationException">It was started before.</exception>
	public Task StartAsync(CancellationToken cancellationToken = default)
	{
		ObjectDisposedException.ThrowIf(this.isDisposed != 0, this);

		return Interlocked.Exchange(ref this.isStarted, 1) == 0
			? this.StartCoreAsync(cancellationToken)
			: throw new InvalidOperationException(ExceptionMessages.StartedBefore);
	}

	/// <summary>
	/// Stops sharing the printers, letting a job being sent to one finish, unless the token is cancelled first. Jobs
	/// collected stay on disk, for the next start, and the cloud end shows the printers as offline after a while.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting for jobs being sent.</param>
	/// <returns>A task that completes once stopped.</returns>
	public async Task StopAsync(CancellationToken cancellationToken = default)
	{
		if (this.isDisposed == 0)
		{
			await this.stopping.CancelAsync().ConfigureAwait(false);
			await this.running.ConfigureAwait(false);
			await this.outbox.StopAsync(cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Gets the printers shared, and how each stands with the cloud end now.
	/// </summary>
	/// <returns>The printers, by their names in the cloud.</returns>
	public IReadOnlyList<SharedPrinter> GetPrinters()
	{
		IReadOnlyList<PrinterSession> started = this.sessions;

		return started.Count > 0
			? started.Select(session => session.Status).ToList()
			: this.printers.Select(printer => new SharedPrinter { Name = printer.Key, PrinterId = printer.Value, State = SharedPrinterState.Connecting }).ToList();
	}

	/// <summary>
	/// Stops the proxy, letting a job being sent finish, and releases its folder. Blocks until it has:
	/// <see cref="DisposeAsync"/> doesn't, and is to be preferred; this is for containers disposed without it.
	/// </summary>
	public void Dispose()
	{
		this.DisposeAsync().AsTask().GetAwaiter().GetResult();
	}

	/// <summary>
	/// Stops the proxy, letting a job being sent finish, and releases its folder.
	/// </summary>
	/// <returns>A task that completes once it has.</returns>
	public async ValueTask DisposeAsync()
	{
		if (Interlocked.Exchange(ref this.isDisposed, 1) != 0)
		{
			return;
		}

		await this.stopping.CancelAsync().ConfigureAwait(false);
		await this.running.ConfigureAwait(false);
		await this.outbox.DisposeAsync().ConfigureAwait(false);

		foreach (PrinterSession session in this.sessions)
		{
			session.Dispose();
		}

		this.connection.Dispose();
		this.stopping.Dispose();
	}

	/// <summary>
	/// Checks options as the proxy needs them.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <exception cref="ArgumentException">One is missing or can't be used.</exception>
	internal static void Validate(CloudPrintProxyOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		if (options.Server is not { IsAbsoluteUri: true } server
			|| (server.Scheme != Uri.UriSchemeHttps && !(server.Scheme == Uri.UriSchemeHttp && CloudPrintProxy.IsThisComputer(server)))
			|| server.UserInfo.Length > 0
			|| server.Query.Length > 0
			|| server.Fragment.Length > 0)
		{
			throw new ArgumentException(ExceptionMessages.ServerNotValid, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.Server)}");
		}

		if (options.AccessTokenProvider is null)
		{
			ArgumentException.ThrowIfNullOrWhiteSpace(options.OfficeId, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.OfficeId)}");
			ArgumentException.ThrowIfNullOrWhiteSpace(options.Secret, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.Secret)}");

			// Basic sign-in divides the two at the first colon
			if (options.OfficeId.Contains(':', StringComparison.Ordinal))
			{
				throw new ArgumentException(ExceptionMessages.OfficeIdHasColon, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.OfficeId)}");
			}
		}
		else if (options.OfficeId.Length > 0 || options.Secret.Length > 0)
		{
			throw new ArgumentException(ExceptionMessages.TwoWaysToSignIn, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.AccessTokenProvider)}");
		}

		if (options.Printers.Count == 0)
		{
			throw new ArgumentException(ExceptionMessages.NoPrinters, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.Printers)}");
		}

		foreach (KeyValuePair<string, string> printer in options.Printers)
		{
			if (!CloudPrintProxy.IsValidName(printer.Key) || string.IsNullOrWhiteSpace(printer.Value))
			{
				throw new ArgumentException(ExceptionMessages.FormatPrinterNotValid(printer.Key), $"{nameof(options)}.{nameof(CloudPrintProxyOptions.Printers)}");
			}
		}

		if (options.RawPrinters.FirstOrDefault(name => !options.Printers.ContainsKey(name)) is { } unknown)
		{
			throw new ArgumentException(ExceptionMessages.FormatRawPrinterNotShared(unknown), $"{nameof(options)}.{nameof(CloudPrintProxyOptions.RawPrinters)}");
		}

		ArgumentException.ThrowIfNullOrWhiteSpace(options.Directory, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.Directory)}");
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.RetryFor, TimeSpan.Zero, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.RetryFor)}");
		ArgumentOutOfRangeException.ThrowIfGreaterThan(options.RetryFor, PrintOutboxOptions.MaximumTime, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.RetryFor)}");
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.MaxDocumentBytes, 0, $"{nameof(options)}.{nameof(CloudPrintProxyOptions.MaxDocumentBytes)}");
	}

	/// <summary>
	/// Tells whether an address is of this computer.
	/// </summary>
	/// <param name="address">The address.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsThisComputer(Uri address)
	{
		return IPAddress.TryParse(address.DnsSafeHost, out IPAddress? ip) ? IPAddress.IsLoopback(ip) : string.Equals(address.Host, "localhost", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Tells whether a name is one a printer can have in the cloud, as the server has it.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsValidName(string name)
	{
		return name.Length is > 0 and <= 64
			&& name.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character is '-' or '_' or '.')
			&& char.IsAsciiLetterOrDigit(name[0])
			&& char.IsAsciiLetterOrDigit(name[^1]);
	}

	/// <summary>
	/// Opens the folder, and starts sharing the printers.
	/// </summary>
	/// <param name="cancellationToken">A token to stop starting.</param>
	/// <returns>A task that completes once started.</returns>
	private async Task StartCoreAsync(CancellationToken cancellationToken)
	{
		ProxyFolder folder = new ProxyFolder(this.directory);

		// First, as it takes the folder's lock
		await this.outbox.StartAsync(cancellationToken).ConfigureAwait(false);
		Guid device = await folder.GetDeviceAsync(cancellationToken).ConfigureAwait(false);

		ProxyServices services = new ProxyServices
		{
			Catalog      = this.catalog,
			Outbox       = this.outbox,
			Connection   = this.connection,
			Folder       = folder,
			Timings      = this.timings,
			TimeProvider = this.timeProvider,
			Logger       = this.logger
		};

		PrinterSession[] started = this.printers
			.OrderBy(printer => printer.Key, StringComparer.Ordinal)
			.Select(printer => new PrinterSession(printer.Key, printer.Value, this.rawPrinters.Contains(printer.Key), device, services))
			.ToArray();

		this.sessions = started;
		CancellationToken stop = this.stopping.Token;
		this.running = Task.WhenAll(started.Select(session => Task.Run(() => session.RunAsync(stop), CancellationToken.None)));
	}
}
