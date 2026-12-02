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
	private ServiceProvider? provider;             // The print systems built last, or null before the first build
	private bool disposed;                         // Whether this has been disposed

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintServices"/> class.
	/// </summary>
	/// <param name="loggerFactory">The demo's logging, which Latiprimere logs through.</param>
	public PrintServices(ILoggerFactory loggerFactory)
	{
		ArgumentNullException.ThrowIfNull(loggerFactory);

		this.loggerFactory = loggerFactory;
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
		ServiceProvider built = this.Build(settings.PrintSystems);

		if (cancellationToken.IsCancellationRequested)
		{
			await built.DisposeAsync().ConfigureAwait(false);
			cancellationToken.ThrowIfCancellationRequested();
		}

		ServiceProvider? previous = Interlocked.Exchange(ref this.provider, built);

		// Tell the pages first, so they stop using the old print systems before they are disposed
		this.Changed?.Invoke(this, EventArgs.Empty);

		if (previous != null)
		{
			await previous.DisposeAsync().ConfigureAwait(false);
		}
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
	/// Registers the print systems the settings ask for in a new container.
	/// </summary>
	/// <param name="printSystems">Which print systems to register.</param>
	/// <returns>The container.</returns>
	private ServiceProvider Build(PrintSystemSettings printSystems)
	{
		ServiceCollection services = new ServiceCollection();

		// Latiprimere logs through the demo's logging, so Diagnostics can show it
		services.AddSingleton(this.loggerFactory);
		services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));

		// The catalog, and each print system that is turned on; one that can't work here is skipped by the catalog
		services.AddLatiprimere();

		if (printSystems.UseCups)
		{
			services.AddLatiprimereCups();
		}

		if (printSystems.UseWindows)
		{
			services.AddLatiprimereWindows();
		}

		if (printSystems.UseIpp)
		{
			services.AddLatiprimereIpp();
		}

		if (printSystems.UsePdfium)
		{
			services.AddLatiprimerePdfium();
		}

		return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
	}
}
