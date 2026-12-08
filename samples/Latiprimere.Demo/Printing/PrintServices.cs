using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// Owns the container Latiprimere's print systems live in, and builds it again from the settings when they change.
/// </summary>
/// <remarks>
/// The print systems are registered exactly as an application registers them, with <c>AddLatiprimere()</c> and one
/// <c>AddLatiprimere…()</c> call for each print system. They are kept apart from the demo's own container, so they
/// can be replaced without recreating the window, and they log through the demo's logging.
/// </remarks>
internal sealed class PrintServices : IPrintServices, IDisposable, IAsyncDisposable
{
	private readonly ILoggerFactory loggerFactory; // The demo's logging, which Latiprimere logs through
	private readonly ISessionPasswords passwords;  // The passwords given this session
	private readonly CupsCertificateTrust cupsTrust; // The demo's check of a CUPS server's certificate
	private readonly string addressStorePath;      // Where network printers' addresses are remembered
	private ServiceProvider? provider;             // The print systems built last, or null before the first build
	private bool disposed;                         // Whether this has been disposed

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintServices"/> class.
	/// </summary>
	/// <param name="loggerFactory">The demo's logging, which Latiprimere logs through.</param>
	/// <param name="passwords">The passwords given this session, handed to the print systems as they are built.</param>
	/// <param name="cupsTrust">The demo's check of a CUPS server's certificate.</param>
	/// <param name="paths">Where the demo keeps its files, among them the network printers' addresses.</param>
	public PrintServices(ILoggerFactory loggerFactory, ISessionPasswords passwords, CupsCertificateTrust cupsTrust, IDemoPaths paths)
	{
		ArgumentNullException.ThrowIfNull(loggerFactory);
		ArgumentNullException.ThrowIfNull(passwords);
		ArgumentNullException.ThrowIfNull(cupsTrust);
		ArgumentNullException.ThrowIfNull(paths);

		this.loggerFactory = loggerFactory;
		this.passwords = passwords;
		this.cupsTrust = cupsTrust;
		this.addressStorePath = Path.Combine(paths.DataDirectory, PrintSystemSetup.AddressStoreFileName);
	}

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <inheritdoc/>
	public IPrinterCatalog Catalog
	{
		get
		{
			ObjectDisposedException.ThrowIf(this.disposed, this);

			ServiceProvider provider = this.provider
				?? throw new InvalidOperationException(DemoStrings.PrintServicesNotApplied);

			return provider.GetRequiredService<IPrinterCatalog>();
		}
	}

	/// <inheritdoc/>
	public IReadOnlyList<ErrorInfo> RefusedSettings { get; private set; } = [];

	/// <inheritdoc/>
	public IReadOnlyList<SkippedPrintSystem> SkippedPrintSystems { get; private set; } = [];

	/// <inheritdoc/>
	public IPdfRasterizer? Rasterizer
	{
		get
		{
			return this.disposed ? null : this.provider?.GetService<IPdfRasterizer>();
		}
	}

	/// <inheritdoc/>
	public async Task ApplyAsync(DemoSettings settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(settings);
		ObjectDisposedException.ThrowIf(this.disposed, this);

		// Build the new print systems before letting go of the old, so the catalog is never missing
		ServiceProvider built = this.Build(settings);

		if (cancellationToken.IsCancellationRequested)
		{
			await built.DisposeAsync().ConfigureAwait(false);
			cancellationToken.ThrowIfCancellationRequested();
		}

		ServiceProvider? previous = Interlocked.Exchange(ref this.provider, built);
		this.SkippedPrintSystems = [];

		// Tell the pages first, so they stop using the old print systems before they are disposed
		this.Changed?.Invoke(this, EventArgs.Empty);

		if (previous != null)
		{
			await previous.DisposeAsync().ConfigureAwait(false);
		}
	}

	/// <inheritdoc/>
	public void RecordListing(PrinterListing listing)
	{
		ArgumentNullException.ThrowIfNull(listing);

		this.SkippedPrintSystems = listing.SkippedPrintSystems;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		// The host disposes its services synchronously when the demo closes
		if (this.disposed)
		{
			return;
		}

		this.disposed = true;
		Interlocked.Exchange(ref this.provider, null)?.Dispose();
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		if (this.disposed)
		{
			return;
		}

		this.disposed = true;

		ServiceProvider? provider = Interlocked.Exchange(ref this.provider, null);

		if (provider != null)
		{
			await provider.DisposeAsync().ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Registers the print systems the settings ask for in a new container, each with its options. A print system
	/// whose saved options the library refuses, as from a file edited by hand, is registered with its defaults
	/// instead, and the Settings page says so.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <returns>The container.</returns>
	private ServiceProvider Build(DemoSettings settings)
	{
		ServiceCollection services = new ServiceCollection();
		List<ErrorInfo> refused = [];

		// Latiprimere logs through the demo's logging, so Diagnostics can show it
		services.AddSingleton(this.loggerFactory);
		services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));

		// The catalog, and each print system that is turned on; one that can't work here is skipped by the catalog
		services.AddLatiprimere();

		if (settings.PrintSystems.UseCups)
		{
			PrintServices.AddOrDefault(
				services,
				refused,
				DemoStrings.CupsSectionTitle,
				target => PrintSystemSetup.AddCups(target, settings.Cups, this.passwords, this.cupsTrust),
				target => PrintSystemSetup.AddCups(target, new CupsSettings(), this.passwords, this.cupsTrust));
		}

		if (settings.PrintSystems.UseWindows)
		{
			PrintServices.AddOrDefault(
				services,
				refused,
				DemoStrings.WindowsSectionTitle,
				target => PrintSystemSetup.AddWindows(target, settings.Windows, this.passwords),
				target => PrintSystemSetup.AddWindows(target, new WindowsSettings(), this.passwords));
		}

		if (settings.PrintSystems.UseIpp)
		{
			PrintServices.AddOrDefault(
				services,
				refused,
				DemoStrings.IppSectionTitle,
				target => PrintSystemSetup.AddIpp(target, settings.Ipp, this.passwords, this.addressStorePath),
				target => PrintSystemSetup.AddIpp(target, new IppSettings(), this.passwords, this.addressStorePath));
		}

		if (settings.PrintSystems.UseAppSocket)
		{
			PrintServices.AddOrDefault(
				services,
				refused,
				DemoStrings.AppSocketSectionTitle,
				target => PrintSystemSetup.AddAppSocket(target, settings.AppSocket),
				target => PrintSystemSetup.AddAppSocket(target, new AppSocketSettings()));
		}

		if (settings.PrintSystems.UsePdfium)
		{
			PrintServices.AddOrDefault(
				services,
				refused,
				DemoStrings.PdfiumSectionTitle,
				target => PrintSystemSetup.AddPdfium(target, settings.Pdfium),
				target => PrintSystemSetup.AddPdfium(target, new PdfiumSettings()));
		}

		this.RefusedSettings = refused;

		return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
	}

	/// <summary>
	/// Registers a print system with its saved options, checked first on a container of their own, or with its
	/// defaults if the library refuses them.
	/// </summary>
	/// <param name="services">Where to register it.</param>
	/// <param name="refused">Where to say its options were refused.</param>
	/// <param name="name">The print system, as the Settings page names it.</param>
	/// <param name="add">Registers it with its saved options.</param>
	/// <param name="addDefaults">Registers it with its defaults.</param>
	private static void AddOrDefault(
		ServiceCollection services,
		List<ErrorInfo> refused,
		string name,
		Func<IServiceCollection, OptionsCheck> add,
		Func<IServiceCollection, OptionsCheck> addDefaults)
	{
		OptionsCheck check = add(new ServiceCollection());

		if (check.HasErrors)
		{
			refused.Add(new ErrorInfo(DemoStrings.FormatSettingsRefusedTitle(name), check.Errors.Values.First()));
			addDefaults(services);
		}
		else
		{
			add(services);
		}
	}
}
