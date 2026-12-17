using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// Job passwords, the PIN that releases a job at the printer, given as the <c>ipp:job-password</c> vendor option:
/// sent only over a protected connection, unless the application allows plain IPP.
/// </summary>
public sealed class IppPrinterJobPasswordTests
{
	private const string Pin = "4711";                                                     // The job's PIN
	private static readonly Uri SecureUri = new Uri("ipps://192.168.1.20:631/ipp/print"); // The printer, over IPPS
	private static readonly Uri PlainUri = new Uri("ipp://192.168.1.20:631/ipp/print");   // The same, over plain IPP

	[Fact]
	public async Task GivenPlainIppWhenAJobPasswordIsGivenThenRefusedBeforeAnythingIsSent()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrinter printer = IppPrinterJobPasswordTests.CreatePrinter(client, IppPrinterJobPasswordTests.PlainUri, context => context);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterJobPasswordTests.Document(), IppPrinterJobPasswordTests.WithPin(), TestContext.Current.CancellationToken);

		// Assert — neither Validate-Job nor Print-Job went, and the message names the key but not the PIN
		PrintException exception = await Assert.ThrowsAsync<PrintException>(submit);
		Assert.Contains("ipp:job-password", exception.Message, StringComparison.Ordinal);
		Assert.Contains("AllowJobPasswordOverPlainIpp", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain(IppPrinterJobPasswordTests.Pin, exception.Message, StringComparison.Ordinal);
		Assert.Empty(client.ValidateJobRequests);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenIppsWhenAJobPasswordIsGivenThenItGoesAsAnOperationAttribute()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrinter printer = IppPrinterJobPasswordTests.CreatePrinter(client, IppPrinterJobPasswordTests.SecureUri, context => context);

		// Act
		await printer.SubmitAsync(IppPrinterJobPasswordTests.Document(), IppPrinterJobPasswordTests.WithPin(), TestContext.Current.CancellationToken);

		// Assert — PWG 5100.11 makes it an operation attribute, so it isn't among the job's
		IppAttribute password = Assert.Single(client.LastVendorAttributes!.Operation, attribute => attribute.Name == "job-password");
		Assert.Equal(Tag.OctetStringWithAnUnspecifiedFormat, password.Tag);
		Assert.DoesNotContain(client.LastVendorAttributes.Job, attribute => attribute.Name == "job-password");
	}

	[Fact]
	public async Task GivenEveryRequestProtectedWhenAJobPasswordIsGivenOverAnIppUriThenItIsSent()
	{
		// Arrange — as CUPS over TLS or its socket, whose queue URIs are ipp://
		FakeIppClient client = new FakeIppClient();
		IppPrinter printer = IppPrinterJobPasswordTests.CreatePrinter(client, IppPrinterJobPasswordTests.PlainUri, context => context with { ProtectsEveryRequest = true });

		// Act
		await printer.SubmitAsync(IppPrinterJobPasswordTests.Document(), IppPrinterJobPasswordTests.WithPin(), TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains(client.LastVendorAttributes!.Operation, attribute => attribute.Name == "job-password");
	}

	[Fact]
	public async Task GivenPlainIppAllowedWhenAJobPasswordIsGivenThenItIsSent()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrinter printer = IppPrinterJobPasswordTests.CreatePrinter(client, IppPrinterJobPasswordTests.PlainUri, context => context with { AllowsJobPasswordOverPlainIpp = true });

		// Act
		await printer.SubmitAsync(IppPrinterJobPasswordTests.Document(), IppPrinterJobPasswordTests.WithPin(), TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains(client.LastVendorAttributes!.Operation, attribute => attribute.Name == "job-password");
	}

	[Fact]
	public async Task GivenPlainIppWhenNoJobPasswordIsGivenThenTheJobIsSent()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrinter printer = IppPrinterJobPasswordTests.CreatePrinter(client, IppPrinterJobPasswordTests.PlainUri, context => context);
		PrintOptions options = new PrintOptions { VendorOptions = new Dictionary<string, string> { ["ipp:print-quality"] = "5" } };

		// Act
		IPrintJob job = await printer.SubmitAsync(IppPrinterJobPasswordTests.Document(), options, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(job);
		Assert.NotNull(client.LastPrintJobRequest);
	}

	/// <summary>
	/// Creates the options of a job released with a PIN.
	/// </summary>
	/// <returns>The options.</returns>
	private static PrintOptions WithPin()
	{
		return new PrintOptions
		{
			VendorOptions = new Dictionary<string, string> { ["ipp:job-password"] = "octetString:" + IppPrinterJobPasswordTests.Pin }
		};
	}

	/// <summary>
	/// Creates a small raw document.
	/// </summary>
	/// <returns>The content.</returns>
	private static PrintContent Document()
	{
		return PrintContent.FromRaw(new MemoryStream("Hello"u8.ToArray()));
	}

	/// <summary>
	/// Creates the printer under test, listing Validate-Job.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <param name="printerUri">The printer's URI.</param>
	/// <param name="adjust">Changes the print context.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client, Uri printerUri, Func<IppPrintContext, IppPrintContext> adjust)
	{
		IppPrintContext context = new IppPrintContextBuilder()
			.WithClient(client)
			.WithDocumentFormats(IppDocumentFormats.Standard)
			.WithValidateJobs(true)
			.Build();

		return new IppPrinter
		(
			adjust(context),
			printerUri,
			new PrinterInfo { Id = "ipp:x", Name = "x" },
			["application/octet-stream", "application/pdf"],
			[IppOperation.PrintJob, IppOperation.ValidateJob]
		);
	}
}
