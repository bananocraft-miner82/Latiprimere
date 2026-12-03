using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Diagnostics;

// DA-6's "done when", in the tests: a job printed through Latiprimere's own catalog, over a fake print system, shows
// on the Diagnostics page as its logs, spans, metrics and health. Other tests emit at the same time, so each looks for
// its own print system's name
public sealed class DiagnosticsForAJobTests
{
	[Fact]
	public async Task GivenAJobPrintedAndOneCancelledWhenThePageRefreshesThenShowsTheirLogsSpansMetricsAndHealth()
	{
		// Arrange: the demo's host, with Latiprimere's catalog over a print system of fake printers and one that fails
		using TemporaryDirectory folder = new TemporaryDirectory();
		FakePrintServices printServices = new FakePrintServices();
		using IHost host = DemoHost.Create(new DemoPaths(folder.FullPath), services => services.AddSingleton<IPrintServices>(printServices));
		DiagnosticsPageViewModel page = host.Services.GetServices<PageViewModel>().OfType<DiagnosticsPageViewModel>().Single();

		string printSystem = "Fake" + Guid.NewGuid().ToString("N");
		string printerId = printSystem + ":Office";
		FakePrintSystem working = new FakePrintSystem(printSystem);
		FakePrintSystem failing = new FakePrintSystem(printSystem + "Down", new PrintException("The print system is down."));
		FakePrinter office = new FakePrinter(TestPrinters.Info(printerId, printSystem));

		working.Printers.Add(office);

		ServiceCollection latiprimere = new ServiceCollection();

		latiprimere.AddSingleton(host.Services.GetRequiredService<ILoggerFactory>());
		latiprimere.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
		latiprimere.AddLatiprimere();
		latiprimere.AddSingleton<IPrintSystem>(working);
		latiprimere.AddSingleton<IPrintSystem>(failing);

		await using ServiceProvider provider = latiprimere.BuildServiceProvider();

		printServices.Catalog = provider.GetRequiredService<IPrinterCatalog>();

		// Act: list, print a job and see it finish, print another and cancel it, then check the printer's health
		IPrinterCatalog catalog = printServices.Catalog;
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		await catalog.GetPrinterListingAsync(cancellationToken);

		IPrinter printer = await catalog.GetPrinterAsync(printerId, cancellationToken);
		IPrintJob printed = await printer.SubmitAsync(PrintContent.FromText("Hello"), PrintOptions.Default, cancellationToken);

		office.Jobs[^1].StatusAnswer = office.Jobs[^1].Status(PrintJobState.Completed, pages: 1);
		await printed.GetStatusAsync(cancellationToken);

		IPrintJob cancelled = await printer.SubmitAsync(PrintContent.FromText("Again"), PrintOptions.Default, cancellationToken);

		await cancelled.CancelAsync(cancellationToken);

		page.Activate();
		await page.Health.PrintersTask;
		page.Health.SelectedPrinter = page.Health.Printers.Single(choice => choice.Id == printerId);
		await page.Health.CheckCommand.ExecuteAsync(null);
		page.Deactivate();
		await page.ActivationTask;
		page.Refresh();

		// Assert: the logs say the failing print system was skipped
		Assert.Contains(page.Logs.Collected, entry => entry.Level == LogLevel.Warning && entry.Message.Contains(failing.Name, StringComparison.Ordinal));

		// The spans: the listings with the print system skipped (the test's and the Health tab's), the job submitted
		// with its ID, and the cancellation
		List<SpanRecord> spans = [.. page.Traces.Collected.Where(span => span.Contains(printSystem))];
		List<SpanRecord> lists = [.. spans.Where(span => span.Name == "latiprimere.catalog.list" && span.Events.Any(spanEvent => spanEvent.Name == "latiprimere.print_system.skipped"))];
		SpanRecord submit = Assert.Single(spans, span => span.Name == "latiprimere.job.submit" && span.Tags.Contains(new TelemetryTag("latiprimere.job.id", printed.Id)));
		SpanRecord cancel = Assert.Single(spans, span => span.Name == "latiprimere.job.cancel");

		Assert.Equal(2, lists.Count);
		Assert.All(lists, list => Assert.Contains(new TelemetryTag("latiprimere.print_system", failing.Name), list.Events[0].Tags));
		Assert.Equal(printSystem, submit.PrintSystem);
		Assert.Equal(printerId, submit.PrinterId);
		Assert.Contains(new TelemetryTag("latiprimere.document.format", "text"), submit.Tags);
		Assert.Equal(SpanOutcome.Succeeded, submit.Outcome);
		Assert.Contains(new TelemetryTag("latiprimere.job.id", cancelled.Id), cancel.Tags);

		// The metrics: two jobs submitted, one finished, one print system skipped
		List<MetricRow> rows = [.. page.Metrics.Rows.Where(row => row.TagsText.Contains(printSystem, StringComparison.Ordinal))];
		MetricRow submitted = Assert.Single(rows, row => row.Instrument.Name == "latiprimere.job.submit.duration");
		MetricRow finished = Assert.Single(rows, row => row.Instrument.Name == "latiprimere.job.finished");
		MetricRow skipped = Assert.Single(rows, row => row.Instrument.Name == "latiprimere.catalog.print_system.skipped");

		Assert.Equal(2, submitted.Series?.Count);
		Assert.Contains("latiprimere.job.state=completed", finished.TagsText, StringComparison.Ordinal);
		Assert.Equal("Total 1", finished.ValuesText);
		Assert.Contains(failing.Name, skipped.TagsText, StringComparison.Ordinal);

		// And the printer's health
		Assert.Equal(HealthStatus.Healthy, page.Health.Result?.Status);
		Assert.Equal("latiprimere:" + printerId, page.Health.Result?.CheckName);
	}

	[Fact]
	public async Task GivenPasswordsGivenThisSessionWhenThePrintSystemsAreUsedThenNoPasswordIsInAnythingCollected()
	{
		// Arrange: the demo itself, signed in to CUPS and to network printers, at addresses with nothing behind them,
		// so every request fails and is logged and traced
		using TemporaryDirectory folder = new TemporaryDirectory();
		using IHost host = DemoHost.Create(new DemoPaths(folder.FullPath));
		DiagnosticsPageViewModel page = host.Services.GetServices<PageViewModel>().OfType<DiagnosticsPageViewModel>().Single();
		ISessionPasswords passwords = host.Services.GetRequiredService<ISessionPasswords>();
		IPrintServices printServices = host.Services.GetRequiredService<IPrintServices>();
		string secret = "Secret-" + Guid.NewGuid().ToString("N");
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		passwords.Set(new PasswordKey(PrintSystemScope.CupsServer), secret);
		passwords.Set(new PasswordKey(PrintSystemScope.IppPrinters), secret);

		await printServices.ApplyAsync(
			new DemoSettings
			{
				PrintSystems = new PrintSystemSettings { UseCups = true, UseWindows = false, UseIpp = true, UsePdfium = false },
				Cups = new CupsSettings { Server = "127.0.0.1:9", SignInUserName = "tester", ConnectTimeout = TimeSpan.FromSeconds(2) },
				Ipp = new IppSettings
				{
					EnableDiscovery = false,
					PrinterUris = ["ipps://127.0.0.1:9/ipp/print"],
					SignInUserName = "tester",
					ConnectTimeout = TimeSpan.FromSeconds(2),
				},
			},
			cancellationToken);

		// Act: list, and for each printer listed read its status and print to it; then check the health of each
		IReadOnlyList<PrinterInfo> listed = [];

		try
		{
			listed = (await printServices.Catalog.GetPrinterListingAsync(cancellationToken)).Printers;
		}
		catch (PrintException)
		{
			// Every print system failed: that is logged and traced too
		}

		foreach (PrinterInfo info in listed)
		{
			try
			{
				IPrinter printer = await printServices.Catalog.GetPrinterAsync(info.Id, cancellationToken);

				await DiagnosticsForAJobTests.IgnoringPrintExceptionsAsync(() => printer.GetStatusAsync(cancellationToken));
				await DiagnosticsForAJobTests.IgnoringPrintExceptionsAsync(() => printer.SubmitAsync(PrintContent.FromText("Hello"), PrintOptions.Default, cancellationToken));
			}
			catch (PrintException)
			{
				// Not found or not answering
			}
		}

		page.Activate();
		await page.Health.PrintersTask;

		foreach (HealthPrinterChoice choice in page.Health.Printers.ToList())
		{
			page.Health.SelectedPrinter = choice;
			await page.Health.CheckCommand.ExecuteAsync(null);
		}

		page.Deactivate();
		await page.ActivationTask;
		page.Refresh();

		// Assert
		string collected = string.Join(
			Environment.NewLine,
			page.Logs.Collected.Select(entry => entry.ToText())
				.Concat(page.Traces.Collected.Select(span => span.ToText()))
				.Concat(page.Metrics.Rows.Select(row => row.ToText()))
				.Append(page.Health.Result?.ToText() ?? string.Empty));

		Assert.NotEmpty(page.Traces.Collected);
		Assert.NotEmpty(page.Logs.Collected);
		Assert.DoesNotContain(secret, collected, StringComparison.Ordinal);
	}

	private static async Task IgnoringPrintExceptionsAsync<T>(Func<Task<T>> action)
	{
		try
		{
			await action();
		}
		catch (PrintException)
		{
			// Expected: nothing answers at the address
		}
	}
}
