using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Latiprimere.CloudPrinting.Proxy.Tests.Fakes;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Outbox.Tests.Fakes;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.CloudPrinting.Proxy.Tests;

/// <summary>
/// Tests for a cloud end that was taken over and then tries to harm the office.
/// </summary>
public sealed class HostileCloudTests : IDisposable
{
	private static readonly byte[] Commands = "\u001B%-12345X@PJL SET PASSWORD=1234\r\n"u8.ToArray();  // Changes a printer's settings

	private readonly TemporaryFolder cloud = new TemporaryFolder();   // The cloud end's folder
	private readonly ProxyTestOffice office = new ProxyTestOffice();  // The office

	[Theory]
	[InlineData("application/octet-stream", DocumentFormat.Pdf)]
	[InlineData("application/octet-stream", DocumentFormat.Raw)]
	[InlineData("application/pdf", DocumentFormat.Raw)]
	[InlineData("image/jpeg", DocumentFormat.Jpeg)]
	[InlineData("image/png", DocumentFormat.Png)]
	[InlineData("text/plain", DocumentFormat.Text)]
	[InlineData("text/plain", DocumentFormat.Raw)]
	[InlineData("application/vnd.hp-pcl", DocumentFormat.Raw)]
	public async Task GivenCommandsForThePrinterWhenSentUnderAnyNameThenNoneReachIt(string sentAs, DocumentFormat alsoTaken)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		this.office.Printer.Capabilities = this.office.Printer.Capabilities with { DocumentFormats = [DocumentFormat.Pdf, alsoTaken] };
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);

		host.Intercept = TakenOverCloud.Answer
		(
			IppOperation.FetchDocument,
			answer => TakenOverCloud.ChangeDocument(TakenOverCloud.ChangeText(answer, "application/pdf", sentAs), HostileCloudTests.Commands)
		);

		// Act
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Aborted);

		// Assert
		Assert.Empty(this.office.Printer.Printed);
		await Eventually.TrueAsync(() => Directory.GetFiles(this.office.Folder, "*.collecting").Length == 0, "nothing to be left of the job");
	}

	[Fact]
	public async Task GivenAPrinterThatTakesRawDocumentsWhenSharedThenTheCloudCanOnlySendThemIfTheOfficeSaysSo()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		this.office.Printer.Capabilities = this.office.Printer.Capabilities with { DocumentFormats = [DocumentFormat.Raw] };

		// Act
		PrinterStatus without;
		PrintJobStatus refused;

		await using (CloudPrintProxy proxy = await this.office.StartAsync(host))
		{
			await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
			IPrinter printer = await host.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);
			without = await printer.GetStatusAsync(TestContext.Current.CancellationToken);
			IPrintJob pdf = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
			refused = await Eventually.StandsAsync(pdf, PrintJobState.Aborted);
		}

		await using CloudPrintProxy allowed = await this.office.StartAsync(host, options => options.RawPrinters.Add("labels"));
		await Eventually.StandsAsync(allowed, SharedPrinterState.Connected);
		IPrinter label = await host.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);
		PrinterCapabilities with = await label.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		using MemoryStream document = new MemoryStream(HostileCloudTests.Commands);
		IPrintJob job = await label.SubmitAsync(PrintContent.FromRaw(document), new PrintOptions(), TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert
		Assert.Equal(PrinterState.Stopped, without.State);
		Assert.Contains("RawPrinters", without.StateMessage, StringComparison.Ordinal);
		Assert.Contains("RawPrinters", refused.StateMessage, StringComparison.Ordinal);
		Assert.Contains(DocumentFormat.Raw, with.DocumentFormats);
		Assert.Equal(HostileCloudTests.Commands, Assert.Single(this.office.Printer.Printed).Document);
		Assert.Single(this.office.Log.Entries, entry => entry.Message.Contains("only takes raw documents", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenARawPrinterThatIsntSharedWhenStartedThenItSaysSo()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);

		// Act
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => this.office.StartAsync(host, options => options.RawPrinters.Add("lables")));

		// Assert
		Assert.Contains("lables", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("document-uri")]
	[InlineData("printer-uri")]
	[InlineData("output-device")]
	[InlineData("output-file")]
	[InlineData("forged\r\nwarn: line\u001B[31m")]
	public async Task GivenAJobThatNamesAnAddressFileOrPrinterWhenCollectedThenItIsRefusedAndNothingIsReached(string name)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		using TcpListener inside = new TcpListener(IPAddress.Loopback, 0);
		inside.Start();
		string address = $"http://{inside.LocalEndpoint}/";
		host.Intercept = TakenOverCloud.Answer(IppOperation.FetchJob, answer => TakenOverCloud.AddAttribute(answer, Tag.Uri, name, address));

		// Act
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Aborted);

		// Assert
		Assert.Empty(this.office.Printer.Printed);
		Assert.False(inside.Pending());
		Assert.DoesNotContain(this.office.Log.Entries, entry => entry.Message.Any(char.IsControl));
	}

	[Fact]
	public async Task GivenAnExplanationWithLineBreaksWhenRefusedThenNeitherTheLogNorTheApplicationGetsThem()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		host.Intercept = TakenOverCloud.Answer(IppOperation.UpdateOutputDeviceAttributes, HostileCloudTests.CreateRefusal);

		// Act
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.TrueAsync(() => proxy.GetPrinters()[0].Message?.Contains("Out of order", StringComparison.Ordinal) == true, "the explanation");

		// Assert
		Assert.DoesNotContain(proxy.GetPrinters()[0].Message!, char.IsControl);
		Assert.DoesNotContain(this.office.Log.Entries, entry => entry.Message.Any(char.IsControl));
	}

	[Fact]
	public async Task GivenEventsToldAgainAndAgainWhenListeningThenTheOfficeDoesntAskWithoutEnd()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		byte[]? events = null;
		int asked = 0;

		host.Intercept = TakenOverCloud.Answer
		(
			IppOperation.GetNotifications,
			answer =>
			{
				Interlocked.Increment(ref asked);

				return events ??= answer;
			}
		);

		// Act
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Completed);
		int before = Volatile.Read(ref asked);
		await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

		// Assert
		Assert.InRange(Volatile.Read(ref asked) - before, 0, 100);
		Assert.Single(this.office.Printer.Printed);
	}

	[Theory]
	[InlineData("^XA^JUF^XZ")]
	[InlineData("\r\n  ~JR")]
	[InlineData("%!PS-Adobe-3.0")]
	[InlineData("@PJL DEFAULT PASSWORD=1")]
	[InlineData("\uFEFF! 0 200 200 210 1")]
	public async Task GivenAPrinterLanguageInPlainCharactersWhenSentAsTextThenItDoesntReachThePrinter(string text)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		this.office.Printer.Capabilities = this.office.Printer.Capabilities with { DocumentFormats = [DocumentFormat.Pdf, DocumentFormat.Text] };
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);

		// Act
		IPrintJob job = await HostileCloudTests.PrintTextAsync(host, text);
		await Eventually.StandsAsync(job, PrintJobState.Aborted);

		// Assert
		Assert.Empty(this.office.Printer.Printed);
	}

	[Theory]
	[InlineData("Dear all,\r\nthe price is ~5% lower.")]
	[InlineData("~ 5% off ^ this")]
	[InlineData("! Mind the step")]
	[InlineData("^")]
	public async Task GivenOrdinaryTextWhenSentThenItPrints(string text)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		this.office.Printer.Capabilities = this.office.Printer.Capabilities with { DocumentFormats = [DocumentFormat.Pdf, DocumentFormat.Text] };
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);

		// Act
		IPrintJob job = await HostileCloudTests.PrintTextAsync(host, text);
		await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert
		Assert.Equal(text, Encoding.UTF8.GetString(Assert.Single(this.office.Printer.Printed).Document));
	}

	[Fact]
	public async Task GivenARawQueueWhenSharedThenNothingReachesItUnlessTheOfficeSaysSo()
	{
		// Arrange: CUPS says such a queue takes any document, and passes each on unread
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		this.office.Printer.Info = this.office.Printer.Info with { MakeAndModel = "Local Raw Printer" };
		this.office.Printer.Capabilities = this.office.Printer.Capabilities with { DocumentFormats = [DocumentFormat.Pdf, DocumentFormat.Raw, DocumentFormat.Text] };
		PrintJobStatus refused;
		int printedWithout;

		// Act
		await using (CloudPrintProxy proxy = await this.office.StartAsync(host))
		{
			await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
			refused = await Eventually.StandsAsync(await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken), PrintJobState.Aborted);
			printedWithout = this.office.Printer.Printed.Count;
		}

		await using CloudPrintProxy allowed = await this.office.StartAsync(host, options => options.RawPrinters.Add("labels"));
		await Eventually.StandsAsync(allowed, SharedPrinterState.Connected);
		await Eventually.StandsAsync(await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken), PrintJobState.Completed);

		// Assert
		Assert.Contains("RawPrinters", refused.StateMessage, StringComparison.Ordinal);
		Assert.Equal(0, printedWithout);
		Assert.Single(this.office.Printer.Printed);
		Assert.Single(this.office.Log.Entries, entry => entry.Message.Contains("only takes raw documents", StringComparison.Ordinal));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.office.Dispose();
		this.cloud.Dispose();
	}

	/// <summary>
	/// Makes a refusal with an explanation that forges a line of a log.
	/// </summary>
	/// <param name="answer">What would have been answered.</param>
	/// <returns>The refusal.</returns>
	private static byte[] CreateRefusal(byte[] answer)
	{
		// Up to and with the request's number, then client-error-not-possible and an explanation
		byte[] explanation = "Out of order\r\nwarn: a forged line \u001B[31m"u8.ToArray();

		return
		[
			.. answer.AsSpan(0, 2), 0x04, 0x04, .. answer.AsSpan(4, 4), 1,
			0x47, 0, 18, .. "attributes-charset"u8, 0, 5, .. "utf-8"u8,
			0x48, 0, 27, .. "attributes-natural-language"u8, 0, 2, .. "en"u8,
			0x41, 0, 14, .. "status-message"u8, 0, (byte)explanation.Length, .. explanation,
			3
		];
	}

	private static async Task<IPrintJob> PrintTextAsync(CloudTestHost host, string text)
	{
		// Latiprimere lays text out by itself, but another client sends it as it is
		OfficeAnswer sent = await host.ConnectClient("shop", "amsterdam").PrintAsync(more: PrintClient.Format("text/plain"), document: Encoding.UTF8.GetBytes(text), cancellationToken: TestContext.Current.CancellationToken);
		Assert.Equal(IppStatusCode.SuccessfulOk, sent.Status);
		IPrinter printer = await host.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);

		return (await printer.GetJobAsync(sent.Jobs[0].GetInteger("job-id")!.Value.ToString(CultureInfo.InvariantCulture), TestContext.Current.CancellationToken))!;
	}
}
