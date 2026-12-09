using System.Collections.Concurrent;

namespace Latiprimere.AppSocket;

/// <summary>
/// Prints raw data to printers reached over AppSocket, port 9100 or another raw port, configured by address
/// (ADR 0073).
/// </summary>
/// <remarks>
/// <para>
/// Printers are identified by their address with the port written out, such as <c>socket://192.168.1.30:9100</c>.
/// Only configured printers are listed, without connecting, so their state is unknown. Looking up an address that
/// isn't configured finds nothing unless <see cref="AppSocketOptions.AllowAnyPrinterAddress"/> is on.
/// </para>
/// <para>
/// There is no discovery: printers that announce port 9100 mostly announce IPP too, which the IPP print system finds,
/// and the label and receipt printers this is for usually announce nothing.
/// </para>
/// </remarks>
internal sealed class AppSocketPrintSystem : IPrintSystem
{
	/// <summary>
	/// The most printers kept that aren't configured, looked up by address with
	/// <see cref="AppSocketOptions.AllowAnyPrinterAddress"/> on. Past it, those with no job waiting or being sent are
	/// forgotten, with the jobs they remember, so lookups of made-up addresses can't fill memory. A forgotten printer
	/// the application still holds is found again by its address, so one address never has two printers, each
	/// sending its own jobs at once.
	/// </summary>
	internal const int MaxUnconfiguredPrinters = 256;

	private readonly AppSocketContext context;                         // Settings shared with printers and jobs
	private readonly IReadOnlyList<AppSocketPrinter> configured;       // The configured printers, in order
	private readonly Dictionary<string, AppSocketPrinter> configuredById; // The same, by identifier
	private readonly ConcurrentDictionary<string, AppSocketPrinter> unconfigured =
		new ConcurrentDictionary<string, AppSocketPrinter>(StringComparer.Ordinal); // Looked up by any address
	private readonly AppSocketPrinter? defaultPrinter;                 // The default printer, if one is set
	private readonly bool allowsAnyPrinterAddress;                     // Whether any address may be looked up
	private readonly AppSocketTransport transport;                     // Sends jobs and checks printers
	private readonly Lock unconfiguredGate = new Lock();               // One forgetting of printers at a time
	private readonly Dictionary<string, WeakReference<AppSocketPrinter>> forgotten =
		new Dictionary<string, WeakReference<AppSocketPrinter>>(StringComparer.Ordinal); // Forgotten, maybe still held; under unconfiguredGate

	/// <summary>
	/// Initialises a new instance of the <see cref="AppSocketPrintSystem"/> class.
	/// </summary>
	/// <param name="context">The settings shared with printers and jobs; disposed with the print system.</param>
	/// <param name="printers">The configured printers, checked, with their addresses.</param>
	/// <param name="defaultAddress">The default printer's address, one of <paramref name="printers"/>, or
	/// <see langword="null"/>.</param>
	/// <param name="allowsAnyPrinterAddress">Whether any address may be looked up.</param>
	public AppSocketPrintSystem
	(
		AppSocketContext                                                       context,
		IReadOnlyList<(AppSocketAddress Address, AppSocketPrinterSettings Settings)> printers,
		AppSocketAddress?                                                      defaultAddress,
		bool                                                                   allowsAnyPrinterAddress
	)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(printers);

		this.context = context;
		this.transport = new AppSocketTransport(context);
		this.allowsAnyPrinterAddress = allowsAnyPrinterAddress;

		this.configured = printers
			.Select(printer => this.CreatePrinter(printer.Address, printer.Settings, isDefault: printer.Address.Id == defaultAddress?.Id))
			.ToList();

		this.configuredById = this.configured.ToDictionary(printer => printer.Info.Id, StringComparer.Ordinal);
		this.defaultPrinter = defaultAddress is null ? null : this.configuredById[defaultAddress.Id];
	}

	/// <inheritdoc/>
	public string Name
	{
		get
		{
			return "AppSocket";
		}
	}

	/// <inheritdoc/>
	/// <remarks>Wherever .NET has sockets: everywhere but the browser and WASI.</remarks>
	public bool IsSupported
	{
		get
		{
			return !OperatingSystem.IsBrowser() && !OperatingSystem.IsWasi();
		}
	}

	/// <inheritdoc/>
	/// <remarks>The configured printers, without connecting to them, so their state is unknown.</remarks>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		this.context.ThrowIfDisposed();

		IReadOnlyList<PrinterInfo> printers = this.configured.Select(printer => printer.Info).ToList();

		return Task.FromResult(printers);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Finds a configured printer by its address, without connecting, or any address with
	/// <see cref="AppSocketOptions.AllowAnyPrinterAddress"/> on. An address given without its port, or with its host in
	/// other case, is the same printer.
	/// </remarks>
	public Task<IPrinter?> FindPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(printerId);
		this.context.ThrowIfDisposed();

		IPrinter? printer = null;

		if (AppSocketAddress.TryParse(printerId, out AppSocketAddress? address))
		{
			if (this.configuredById.TryGetValue(address.Id, out AppSocketPrinter? configuredPrinter))
			{
				printer = configuredPrinter;
			}
			else if (this.allowsAnyPrinterAddress)
			{
				printer = this.GetUnconfiguredPrinter(address);
			}
		}

		return Task.FromResult(printer);
	}

	/// <inheritdoc/>
	public Task<IPrinter?> FindDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		this.context.ThrowIfDisposed();

		return Task.FromResult<IPrinter?>(this.defaultPrinter);
	}

	/// <summary>
	/// Stops jobs still being sent, and makes the print system and its printers unusable.
	/// </summary>
	public void Dispose()
	{
		this.context.Dispose();
	}

	/// <summary>
	/// Gets the printer kept for an address that isn't configured, making it the first time.
	/// </summary>
	/// <param name="address">The address.</param>
	/// <returns>The printer.</returns>
	private AppSocketPrinter GetUnconfiguredPrinter(AppSocketAddress address)
	{
		if (this.unconfigured.TryGetValue(address.Id, out AppSocketPrinter? known))
		{
			return known;
		}

		lock (this.unconfiguredGate)
		{
			if (this.unconfigured.TryGetValue(address.Id, out known))
			{
				return known;
			}

			if (this.unconfigured.Count >= AppSocketPrintSystem.MaxUnconfiguredPrinters)
			{
				this.ForgetIdlePrinters();
			}

			// A printer forgotten while the application still held it is taken back, rather than a second made with
			// its own connection gate and jobs
			AppSocketPrinter printer = this.forgotten.Remove(address.Id, out WeakReference<AppSocketPrinter>? held) && held.TryGetTarget(out AppSocketPrinter? kept)
				? kept
				: this.CreatePrinter(address, settings: null, isDefault: false);

			this.unconfigured[address.Id] = printer;

			return printer;
		}
	}

	/// <summary>
	/// Forgets the printers that aren't configured and have no job waiting or being sent, keeping only a weak
	/// reference to each, and drops the references to those no longer held. Called under the gate.
	/// </summary>
	private void ForgetIdlePrinters()
	{
		foreach (KeyValuePair<string, WeakReference<AppSocketPrinter>> entry in this.forgotten.ToList())
		{
			if (!entry.Value.TryGetTarget(out _))
			{
				this.forgotten.Remove(entry.Key);
			}
		}

		foreach (KeyValuePair<string, AppSocketPrinter> idle in this.unconfigured.Where(entry => !entry.Value.HasUnfinishedJobs).ToList())
		{
			if (this.unconfigured.TryRemove(idle))
			{
				this.forgotten[idle.Key] = new WeakReference<AppSocketPrinter>(idle.Value);
			}
		}
	}

	/// <summary>
	/// Makes a printer.
	/// </summary>
	/// <param name="address">Its address.</param>
	/// <param name="settings">How it is shown, or <see langword="null"/> for an address that isn't configured.</param>
	/// <param name="isDefault">Whether it is the default printer.</param>
	/// <returns>The printer.</returns>
	private AppSocketPrinter CreatePrinter(AppSocketAddress address, AppSocketPrinterSettings? settings, bool isDefault)
	{
		PrinterInfo info = new PrinterInfo
		{
			Id           = address.Id,
			Name         = string.IsNullOrWhiteSpace(settings?.Name) ? address.DisplayName : settings.Name,
			Location     = settings?.Location,
			MakeAndModel = settings?.MakeAndModel,
			State        = PrinterState.Unknown,
			IsDefault    = isDefault
		};

		return new AppSocketPrinter(address, info, this.context, this.transport);
	}
}
