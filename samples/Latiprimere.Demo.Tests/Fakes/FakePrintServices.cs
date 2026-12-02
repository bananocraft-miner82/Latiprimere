using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// Print services that record the settings applied, and have no catalog.
/// </summary>
internal sealed class FakePrintServices : IPrintServices
{
	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <summary>Gets the settings applied, in order.</summary>
	public List<DemoSettings> Applied { get; } = [];

	/// <inheritdoc/>
	public IPrinterCatalog Catalog
	{
		get
		{
			throw new NotSupportedException("The fake print services have no catalog.");
		}
	}

	/// <inheritdoc/>
	public Task ApplyAsync(DemoSettings settings, CancellationToken cancellationToken)
	{
		this.Applied.Add(settings);
		this.Changed?.Invoke(this, EventArgs.Empty);

		return Task.CompletedTask;
	}
}
