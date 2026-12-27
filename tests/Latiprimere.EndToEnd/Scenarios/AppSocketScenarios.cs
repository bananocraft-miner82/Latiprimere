using System.Text;
using Latiprimere.AppSocket;
using Latiprimere.Documents;
using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fakes;
using Latiprimere.Testing.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// Printing to a printer on port 9100 over AppSocket, checked on the scripted socket printer, which records what each
/// connection sends (ADR 0073).
/// </summary>
public static class AppSocketScenarios
{
	/// <summary>
	/// A built label and receipt reach the printer byte for byte, each over its own connection, closed cleanly.
	/// </summary>
	public static readonly Scenario BuiltLabelAndReceipt = new Scenario
	{
		Id = "appsocket.submission.built-label-and-receipt",
		Area = ScenarioArea.Submission,
		Title = "A ZPL label and an ESC/POS receipt built with Latiprimere.Documents.Commands reach a printer on a raw port byte for byte, each over its own connection, shut down cleanly, and each job is completed, meaning sent",
		Needs = TargetNeeds.None,
		RunAsync = AppSocketScenarios.BuiltLabelAndReceiptAsync
	};

	/// <summary>
	/// A document's pages reach a label printer as ZPL, rendered in its dots (ADR 0090).
	/// </summary>
	public static readonly Scenario DocumentAsLabels = new Scenario
	{
		Id = "appsocket.submission.document-as-labels",
		Area = ScenarioArea.Submission,
		Title = "A document of two pages laid out with Latiprimere.Documents, with text, a line, a table, a Code 128 barcode and a QR code, made into a ZPL label for each page by Latiprimere.Documents.Rendering and PDFium, the size of the page in the printer's dots, reaches a printer on a raw port byte for byte in one job, two copies of each",
		Needs = TargetNeeds.None,
		RunAsync = AppSocketScenarios.DocumentAsLabelsAsync
	};

	/// <summary>
	/// A printer that refuses the connection, as one busy with another computer does, is tried again until it takes
	/// the job, which arrives once.
	/// </summary>
	public static readonly Scenario BusyPrinter = new Scenario
	{
		Id = "appsocket.submission.busy-printer",
		Area = ScenarioArea.Faults,
		Title = "A printer on a raw port that refuses connections for a while, then listens, gets the job once it does, and only once",
		Needs = TargetNeeds.None,
		RunAsync = AppSocketScenarios.BusyPrinterAsync
	};

	/// <summary>
	/// Two jobs sent to one printer at once go one after the other, each over its own connection, never mixed.
	/// </summary>
	public static readonly Scenario OneJobAtATime = new Scenario
	{
		Id = "appsocket.lifecycle.one-job-at-a-time",
		Area = ScenarioArea.Lifecycle,
		Title = "Two jobs sent at once to one printer on a raw port go one after the other, each whole over its own connection, and the printer's jobs list both as sent",
		Needs = TargetNeeds.None,
		RunAsync = AppSocketScenarios.OneJobAtATimeAsync
	};

	/// <summary>
	/// The longest a scenario waits for the scripted printer.
	/// </summary>
	private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

	/// <summary>
	/// Runs <see cref="BuiltLabelAndReceipt"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task BuiltLabelAndReceiptAsync(ScenarioContext context)
	{
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		await using CatalogFixture fixture = AppSocketScenarios.CreateCatalog(fake.Address, busyRetry: TimeSpan.Zero);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(fake.PrinterId, context.CancellationToken);
		context.CheckEqual("the printer is the AppSocket print system's", "AppSocket", printer.Info.PrintSystemName);

		ZplLabel label = new ZplLabel(new ZplLabelSettings { WidthMillimeters = 100, LengthMillimeters = 60 })
			.Text(40, 30, "Order 1042 ^ café", ZplFont.Scalable(40))
			.Code128(40, 90, "1042", heightDots: 80)
			.QrCode(500, 90, "https://example.com/track/1042");

		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CodePage = EscPosCodePage.Pc858 })
			.Bold()
			.Line("Corner Café")
			.Normal()
			.Columns("Flat white", "€3.20")
			.QrCode("https://example.com/receipts/1042")
			.Cut();

		IPrintJob labelJob = await printer.SubmitAsync(label.ToPrintContent(), new PrintOptions { JobName = "Label" }, context.CancellationToken);
		IPrintJob receiptJob = await printer.SubmitAsync(receipt.ToPrintContent(), new PrintOptions { JobName = "Receipt" }, context.CancellationToken);
		PrintJobStatus labelStatus = await labelJob.GetStatusAsync(context.CancellationToken);
		PrintJobStatus receiptStatus = await receiptJob.GetStatusAsync(context.CancellationToken);

		context.CheckEqual("the label's job is completed once sent", PrintJobState.Completed, labelStatus.State);
		context.CheckEqual("the receipt's job is completed once sent", PrintJobState.Completed, receiptStatus.State);
		context.Check("the job's message says the printer doesn't report printing", labelStatus.StateMessage?.Contains("don't report", StringComparison.Ordinal) == true, labelStatus.StateMessage);

		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(2, AppSocketScenarios.Wait);
		context.RequireEqual("the printer took two connections", 2, connections.Count);

		byte[] labelBytes = label.ToArray();
		byte[] receiptBytes = receipt.ToArray();
		context.Check("the printer received the label byte for byte", connections[0].Data.AsSpan().SequenceEqual(labelBytes), $"{connections[0].Data.Length} bytes received, {labelBytes.Length} sent");
		context.Check("the printer received the receipt byte for byte", connections[1].Data.AsSpan().SequenceEqual(receiptBytes), $"{connections[1].Data.Length} bytes received, {receiptBytes.Length} sent");
		context.Check("each connection's sending side was shut down cleanly", connections.All(connection => connection.SawEnd && !connection.WasReset));
	}

	/// <summary>
	/// Runs <see cref="DocumentAsLabels"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task DocumentAsLabelsAsync(ScenarioContext context)
	{
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		await using CatalogFixture fixture = AppSocketScenarios.CreateCatalog(fake.Address, busyRetry: TimeSpan.Zero);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(fake.PrinterId, context.CancellationToken);

		Document document = Document.Create(PageSettings.For(MediaSize.Custom(102, 152)), builder => builder.Content(content =>
		{
			content.Text("Order 1042", TextStyle.Default.WithSize(18).Bold());
			content.HorizontalLine(Length.FromPoints(1));

			content.Table(table =>
			{
				table.Columns(columns =>
				{
					columns.Relative(3);
					columns.Relative(1);
				});
				table.Row("Coffee beans, 1 kg", "2");
			});

			content.Barcode(BarcodeKind.Code128, "1042", Length.FromMillimeters(20));
			content.PageBreak();
			content.QrCode("https://example.com/track/1042");
		}));

		IReadOnlyList<ZplLabel> labels = document.ToZplLabels(new PdfiumRasterizer(), new ZplLabelSettings { Dpi = 203 });
		context.RequireEqual("there is a label for each page", 2, labels.Count);
		context.Check("each label is 102 by 152 mm in 203 dpi dots", labels.All(label => label.WidthDots == 815 && label.LengthDots == 1215), $"{labels[0].WidthDots} by {labels[0].LengthDots}");

		IPrintJob job = await printer.SubmitAsync(ZplLabel.Combine(labels, copies: 2), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus status = await job.GetStatusAsync(context.CancellationToken);
		context.CheckEqual("the job is completed once sent", PrintJobState.Completed, status.State);

		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketScenarios.Wait);
		context.RequireEqual("the printer took one connection", 1, connections.Count);

		byte[] sent = [.. labels.SelectMany(label => label.ToArray(copies: 2))];
		string received = Encoding.ASCII.GetString(connections[0].Data);
		context.Check("the printer received the labels byte for byte", connections[0].Data.AsSpan().SequenceEqual(sent), $"{connections[0].Data.Length} bytes received, {sent.Length} sent");
		context.CheckEqual("each label has its page as a graphic", 2, received.Split("^GFA,").Length - 1);
		context.CheckEqual("each label is printed twice", 2, received.Split("^PQ2").Length - 1);
	}

	/// <summary>
	/// Runs <see cref="BusyPrinter"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task BusyPrinterAsync(ScenarioContext context)
	{
		// The printer holds its port throughout, refusing until it accepts, so nothing else can take the port meanwhile
		await using FakeSocketPrinter fake = FakeSocketPrinter.StartRefusing();
		RecordingLoggerFactory logs = new RecordingLoggerFactory();
		await using CatalogFixture fixture = AppSocketScenarios.CreateCatalog(fake.Address, busyRetry: TimeSpan.FromSeconds(30), logs);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(fake.PrinterId, context.CancellationToken);
		byte[] data = "^XA^FO40,40^A0N,40^FDBusy^FS^XZ"u8.ToArray();

		// Accepted once a connection has been refused and the job is to be tried again, rather than after a fixed time:
		// on Windows a refusal takes about two seconds, and a connection still being tried when the printer starts
		// accepting is taken on its first try, so the retry wouldn't be what was shown
		Task<IPrintJob> submission = printer.SubmitAsync(PrintContent.FromRaw(new MemoryStream(data)), PrintOptions.Default, context.CancellationToken);
		await logs.Logger.WaitForEntryAsync("turned the connection away, so it is tried again", AppSocketScenarios.Wait, context.CancellationToken);
		context.Check("the job is tried again while the printer refuses, and waits", !submission.IsCompleted);

		fake.AcceptFromNow();
		IPrintJob job = await submission.WaitAsync(AppSocketScenarios.Wait, context.CancellationToken);
		PrintJobStatus status = await job.GetStatusAsync(context.CancellationToken);
		context.CheckEqual("the job is completed once the printer takes it", PrintJobState.Completed, status.State);

		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, AppSocketScenarios.Wait);
		context.CheckEqual("the printer took one connection", 1, connections.Count);
		context.Check("the printer received the job once, byte for byte", connections[0].Data.AsSpan().SequenceEqual(data));
	}

	/// <summary>
	/// Runs <see cref="OneJobAtATime"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task OneJobAtATimeAsync(ScenarioContext context)
	{
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		await using CatalogFixture fixture = AppSocketScenarios.CreateCatalog(fake.Address, busyRetry: TimeSpan.Zero);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(fake.PrinterId, context.CancellationToken);

		// Large enough that two connections at once would mix them
		byte[] first = new byte[400_000];
		byte[] second = new byte[400_000];
		Array.Fill(first, (byte)'A');
		Array.Fill(second, (byte)'B');

		await Task.WhenAll
		(
			printer.SubmitAsync(PrintContent.FromRaw(new MemoryStream(first)), new PrintOptions { JobName = "First" }, context.CancellationToken),
			printer.SubmitAsync(PrintContent.FromRaw(new MemoryStream(second)), new PrintOptions { JobName = "Second" }, context.CancellationToken)
		);

		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(2, AppSocketScenarios.Wait);
		context.RequireEqual("the printer took two connections", 2, connections.Count);
		context.Check("each connection carried one whole job", connections.All(connection => connection.Data.AsSpan().SequenceEqual(first) || connection.Data.AsSpan().SequenceEqual(second)));

		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true }, context.CancellationToken);
		context.CheckEqual("the printer's jobs list both", 2, jobs.Count);
		context.Check("both are completed", jobs.All(job => job.Status.State == PrintJobState.Completed));
		context.CheckEqual("no job is still waiting", 0, (await printer.GetJobsAsync(cancellationToken: context.CancellationToken)).Count);
	}

	/// <summary>
	/// Builds a catalog with the AppSocket print system and one printer.
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="busyRetry">How long to keep trying a printer that refuses.</param>
	/// <param name="loggerFactory">Where the print system logs, or <see langword="null"/> for nowhere.</param>
	/// <returns>The catalog.</returns>
	private static CatalogFixture CreateCatalog(Uri address, TimeSpan busyRetry, ILoggerFactory? loggerFactory = null)
	{
		return new CatalogFixture(services =>
		{
			if (loggerFactory is not null)
			{
				services.AddSingleton(loggerFactory);
			}

			services.AddLatiprimereAppSocket(options =>
			{
				options.Printers.Add(new AppSocketPrinterSettings { Address = address, Name = "End-to-end socket printer" });
				options.BusyRetryDuration = busyRetry;
				options.CloseTimeout = TimeSpan.FromSeconds(5);
			});
		});
	}
}
