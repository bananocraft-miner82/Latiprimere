using System.Diagnostics;
using Latiprimere.Testing.Fakes;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using Xunit;

namespace Latiprimere.Windows.Tests;

/// <summary>
/// What the Windows spooler adds to the catalog's span for a submission (ADR 0065). The catalog isn't used here, so
/// each test starts a span of Latiprimere's name itself, as the catalog does.
/// </summary>
public sealed class WindowsTelemetryTests
{
	[Fact]
	public async Task GivenRawDataWhenSubmittedThenTheCatalogsSpanSaysItWentThroughTheDriver()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		WindowsPrintContext context = new WindowsPrintContextBuilder().WithSpool(new FakeWinSpool { NextJobId = 31 }).Build();
		((FakeWinSpool)context.Spool).AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		WindowsPrinter printer = new WindowsPrinter(context, "Office", driverName: null, portName: null, new PrinterInfo { Id = "windows:Office", Name = "Office" });
		using MemoryStream document = new MemoryStream([0x1B, 0x40]);
		Activity span = TelemetryRecorder.StartCatalogSpan("latiprimere.job.submit");

		// Act
		await printer.SubmitAsync(PrintContent.FromRaw(document), PrintOptions.Default, TestContext.Current.CancellationToken);
		span.Stop();

		// Assert
		Assert.Equal("driver", span.GetTagItem("latiprimere.windows.route"));
		Assert.DoesNotContain(span.Events, spanEvent => spanEvent.Name == "latiprimere.windows.ipp_fallback");
	}
}
