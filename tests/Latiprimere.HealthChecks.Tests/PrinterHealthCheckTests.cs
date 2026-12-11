using Latiprimere.HealthChecks.Tests.Fakes;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Xunit;

namespace Latiprimere.HealthChecks.Tests;

public sealed class PrinterHealthCheckTests
{
	[Theory]
	[InlineData(PrinterState.Idle, "idle")]
	[InlineData(PrinterState.Processing, "processing")]
	public async Task GivenAPrinterIdleOrPrintingWhenCheckedThenItIsHealthy(PrinterState state, string expectedState)
	{
		// Arrange — state is the printer's (provided by InlineData above)
		StatusPrinter printer = new StatusPrinter("ipp:dnssd:Office") { State = state };

		// Act
		HealthCheckResult result = await PrinterHealthCheckTests.CheckAsync(printer, "ipp:dnssd:Office");

		// Assert
		Assert.Equal(HealthStatus.Healthy, result.Status);
		Assert.Contains(expectedState, result.Description, StringComparison.Ordinal);
		Assert.Equal(state.ToString(), result.Data[PrinterHealthCheck.StateKey]);
	}

	[Theory]
	[InlineData(PrinterState.Stopped, true)]
	[InlineData(PrinterState.Unknown, null)]
	[InlineData(PrinterState.Idle, false)]
	public async Task GivenAPrinterStoppedUnknownOrRefusingJobsWhenCheckedThenItIsDegraded(PrinterState state, bool? isAcceptingJobs)
	{
		// Arrange — stopped, a state it doesn't say, and idle but refusing jobs (provided by InlineData above)
		StatusPrinter printer = new StatusPrinter("windows:Office") { State = state, IsAcceptingJobs = isAcceptingJobs };

		// Act
		HealthCheckResult result = await PrinterHealthCheckTests.CheckAsync(printer, "windows:Office");

		// Assert
		Assert.Equal(HealthStatus.Degraded, result.Status);
		Assert.Equal(isAcceptingJobs == false, result.Description!.Contains("refuses jobs", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenAPrintersStateWhenCheckedThenItsMessageReasonsAndAcceptingAreInTheData()
	{
		// Arrange
		StatusPrinter printer = new StatusPrinter("cups:Office")
		{
			State           = PrinterState.Stopped,
			StateMessage    = "Out of paper",
			StateReasons    = ["media-empty-error"],
			IsAcceptingJobs = true
		};

		// Act
		HealthCheckResult result = await PrinterHealthCheckTests.CheckAsync(printer, "cups:Office");

		// Assert
		Assert.Equal("Out of paper", result.Data[PrinterHealthCheck.StateMessageKey]);
		Assert.Equal(new[] { "media-empty-error" }, result.Data[PrinterHealthCheck.StateReasonsKey]);
		Assert.Equal(true, result.Data[PrinterHealthCheck.IsAcceptingJobsKey]);
	}

	[Fact]
	public async Task GivenAPrinterWithAnEmptySupplyWhenCheckedThenItIsStillHealthyWithItsSuppliesInTheData()
	{
		// Arrange
		PrinterSupply[] supplies = [new PrinterSupply { Name = "Black Toner", Type = "toner", Level = 0 }];
		StatusPrinter printer = new StatusPrinter("ipp:dnssd:Office") { StateReasons = ["toner-empty-warning"], Supplies = supplies };

		// Act
		HealthCheckResult result = await PrinterHealthCheckTests.CheckAsync(printer, "ipp:dnssd:Office");

		// Assert
		Assert.Equal(HealthStatus.Healthy, result.Status);
		Assert.Equal(supplies, result.Data[PrinterHealthCheck.SuppliesKey]);
	}

	[Fact]
	public async Task GivenAPrinterReportingNoSuppliesWhenCheckedThenTheDataHasNoSupplies()
	{
		// Arrange
		StatusPrinter printer = new StatusPrinter("windows:Office");

		// Act
		HealthCheckResult result = await PrinterHealthCheckTests.CheckAsync(printer, "windows:Office");

		// Assert
		Assert.False(result.Data.ContainsKey(PrinterHealthCheck.SuppliesKey));
	}

	[Fact]
	public async Task GivenAPrinterThatCantBeReadWhenCheckedThenTheFailureStatusIsReportedWithTheException()
	{
		// Arrange
		PrintException failure = new PrintException("The printer didn't answer.");
		StatusPrinter printer = new StatusPrinter("ipp:dnssd:Office") { Failure = failure };

		// Act
		HealthCheckResult result = await PrinterHealthCheckTests.CheckAsync(printer, "ipp:dnssd:Office", HealthStatus.Degraded);

		// Assert
		Assert.Equal(HealthStatus.Degraded, result.Status);
		Assert.Same(failure, result.Exception);
		Assert.Contains("didn't answer", result.Description, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAPrinterTheCatalogDoesntKnowWhenCheckedThenItIsUnhealthy()
	{
		// Arrange
		StatusPrinter printer = new StatusPrinter("ipp:dnssd:Office");

		// Act
		HealthCheckResult result = await PrinterHealthCheckTests.CheckAsync(printer, "ipp:dnssd:Warehouse");

		// Assert
		Assert.Equal(HealthStatus.Unhealthy, result.Status);
		Assert.IsType<PrinterNotFoundException>(result.Exception);
	}

	/// <summary>
	/// Checks a printer through a catalog that knows it, as the health check service runs a registered check.
	/// </summary>
	/// <param name="printer">The printer the catalog knows.</param>
	/// <param name="printerId">The printer checked.</param>
	/// <param name="failureStatus">The registration's failure status.</param>
	/// <returns>The result.</returns>
	private static Task<HealthCheckResult> CheckAsync(StatusPrinter printer, string printerId, HealthStatus failureStatus = HealthStatus.Unhealthy)
	{
		PrinterHealthCheck check = new PrinterHealthCheck(new OnePrinterCatalog(printer), printerId);
		HealthCheckContext context = new HealthCheckContext
		{
			Registration = new HealthCheckRegistration("printer", check, failureStatus, tags: null)
		};

		return check.CheckHealthAsync(context, TestContext.Current.CancellationToken);
	}
}
