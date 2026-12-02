using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Rendering;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// Print services with the catalog the test gives, recording the settings applied.
/// </summary>
internal sealed class FakePrintServices : IPrintServices
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FakePrintServices"/> class.
	/// </summary>
	/// <param name="catalog">The catalog, or null for an empty one.</param>
	public FakePrintServices(IPrinterCatalog? catalog = null)
	{
		this.Catalog = catalog ?? new FakePrinterCatalog();
	}

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <summary>Gets the settings applied, in order.</summary>
	public List<DemoSettings> Applied { get; } = [];

	/// <inheritdoc/>
	public IPrinterCatalog Catalog { get; set; }

	/// <inheritdoc/>
	public IPdfRasterizer? Rasterizer { get; set; }

	/// <inheritdoc/>
	public Task ApplyAsync(DemoSettings settings, CancellationToken cancellationToken)
	{
		this.Applied.Add(settings);
		this.Changed?.Invoke(this, EventArgs.Empty);

		return Task.CompletedTask;
	}
}
