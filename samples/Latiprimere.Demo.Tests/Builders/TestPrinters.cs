using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Printers;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Demo.Tests.Builders;

/// <summary>
/// Builds the printers, pages and tabs the tests use.
/// </summary>
internal static class TestPrinters
{
	/// <summary>The longest a test waits for work on another thread, such as a status arriving.</summary>
	public static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

	/// <summary>
	/// Describes a printer as a catalog lists it.
	/// </summary>
	/// <param name="id">Its ID.</param>
	/// <param name="printSystemName">Its print system.</param>
	/// <param name="isDefault">Whether it is its print system's default.</param>
	/// <returns>The description.</returns>
	public static PrinterInfo Info(string id, string printSystemName = "CUPS", bool isDefault = false)
	{
		return new PrinterInfo
		{
			Id = id,
			Name = id,
			State = PrinterState.Idle,
			IsDefault = isDefault,
			PrintSystemName = printSystemName,
		};
	}

	/// <summary>
	/// Makes a fake printer.
	/// </summary>
	/// <param name="id">Its ID.</param>
	/// <param name="printSystemName">Its print system.</param>
	/// <returns>The printer.</returns>
	public static FakePrinter Printer(string id, string printSystemName = "CUPS")
	{
		return new FakePrinter(TestPrinters.Info(id, printSystemName));
	}

	/// <summary>
	/// Makes a status.
	/// </summary>
	/// <param name="state">Its state.</param>
	/// <param name="reasons">Its reasons.</param>
	/// <returns>The status.</returns>
	public static PrinterStatus Status(PrinterState state, params string[] reasons)
	{
		return new PrinterStatus
		{
			PrinterId = "office",
			State = state,
			StateReasons = reasons,
			Timestamp = DateTimeOffset.Now,
		};
	}

	/// <summary>
	/// Makes the Printers page over a catalog.
	/// </summary>
	/// <param name="catalog">The catalog.</param>
	/// <param name="settings">The settings, or null for the defaults, saved to a store of their own.</param>
	/// <param name="services">The view services, or null for new ones.</param>
	/// <returns>The page.</returns>
	public static PrintersPageViewModel Page(FakePrinterCatalog catalog, ICurrentSettings? settings = null, FakeViewServices? services = null)
	{
		FakeViewServices view = services ?? new FakeViewServices();

		return new PrintersPageViewModel(new FakePrintServices(catalog), settings ?? TestPrinters.Settings(new FakeSettingsStore()), view, view, view, view, new SessionJobs());
	}

	/// <summary>
	/// Makes settings kept in a fake store.
	/// </summary>
	/// <param name="store">The store.</param>
	/// <returns>The settings, the defaults until they are loaded.</returns>
	public static CurrentSettings Settings(FakeSettingsStore store)
	{
		return new CurrentSettings(store, NullLogger<CurrentSettings>.Instance);
	}

	/// <summary>
	/// Makes the view services a printer's tabs use.
	/// </summary>
	/// <param name="services">The fake behind them.</param>
	/// <param name="jobs">The session's jobs, or null for a new list.</param>
	/// <param name="printServices">The print services, for the rasteriser, or null for ones without.</param>
	/// <returns>The services.</returns>
	public static PrinterViewServices ViewServices(FakeViewServices services, ISessionJobs? jobs = null, FakePrintServices? printServices = null)
	{
		return new PrinterViewServices(services, services, services, services, jobs ?? new SessionJobs(), printServices ?? new FakePrintServices());
	}

	/// <summary>
	/// Waits for work on another thread to bring something about.
	/// </summary>
	/// <param name="condition">What it brings about.</param>
	/// <returns>A task that completes once it is true.</returns>
	public static async Task WaitUntilAsync(Func<bool> condition)
	{
		DateTime limit = DateTime.UtcNow + TestPrinters.WaitLimit;

		while (!condition())
		{
			Assert.True(DateTime.UtcNow < limit, "Waited too long.");
			await Task.Delay(10, TestContext.Current.CancellationToken);
		}
	}
}
