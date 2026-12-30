using System.Text;
using System.Text.Json;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Outbox.Tests.Fakes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Latiprimere.CloudPrinting.Server.Tests;

/// <summary>
/// Tests for offices' printers as the application sees them: through the catalog, as any printer.
/// </summary>
public sealed class CloudPrintingTests : IDisposable
{
	private const string Labels = "cloud:amsterdam/labels";          // The printer

	private readonly TemporaryFolder folder = new TemporaryFolder(); // The application's folder

	[Fact]
	public async Task GivenASharedPrinterWhenListedThenItIsDescribedWithoutTheOfficesAddresses()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);

		// Act
		PrinterInfo listed = Assert.Single(await host.Catalog.GetPrintersAsync(TestContext.Current.CancellationToken), printer => printer.Id == CloudPrintingTests.Labels);
		IPrinter printer = await host.Catalog.GetPrinterAsync("cloud:Amsterdam/LABELS", TestContext.Current.CancellationToken);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		PrinterDetails details = await printer.GetDetailsAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(listed, printer.Info);
		Assert.Equal("amsterdam/labels", listed.Name);
		Assert.Equal("Example LaserPrinter 9", listed.MakeAndModel);
		Assert.Equal("First floor", listed.Location);
		Assert.Equal(PrinterState.Idle, listed.State);
		Assert.Contains(DuplexMode.LongEdge, capabilities.DuplexModes);
		Assert.DoesNotContain("10.1.2.3", details.ToString(), StringComparison.Ordinal);
		await Assert.ThrowsAsync<PrinterNotFoundException>(() => host.Catalog.GetPrinterAsync("cloud:amsterdam/other", TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenAnOfficeThatIsAwayWhenPrintedThenTheJobWaitsOverARestartAndNothingOnDiskCanBeRead()
	{
		// Arrange
		ManualTimeProvider clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
		string jobId;

		await using (CloudTestHost first = await CloudTestHost.StartAsync(this.folder, clock: clock))
		{
			await first.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
			clock.Advance(TimeSpan.FromMinutes(3));
			IPrinter away = await first.Catalog.GetPrinterAsync(CloudPrintingTests.Labels, TestContext.Current.CancellationToken);
			Assert.Equal(PrinterState.Stopped, away.Info.State);
			jobId = (await first.PrintAsync(options: new PrintOptions { JobName = "Payslip Janssen" }, cancellationToken: TestContext.Current.CancellationToken)).Id;
		}

		string[] files = Directory.GetFiles(Path.Combine(this.folder.Path, "jobs"), "*", SearchOption.AllDirectories);
		string documentFile = Encoding.Latin1.GetString(File.ReadAllBytes(Assert.Single(files, file => file.EndsWith(".document", StringComparison.Ordinal))));
		string jobFile = CloudPrintingTests.ReadStored(Assert.Single(files, file => file.EndsWith(".job", StringComparison.Ordinal)));
		string printerFile = CloudPrintingTests.ReadStored(Assert.Single(files, file => file.EndsWith("printer.json", StringComparison.Ordinal)));

		// Act
		await using CloudTestHost second = await CloudTestHost.StartAsync(this.folder, clock: clock);
		IPrinter printer = await second.Catalog.GetPrinterAsync(CloudPrintingTests.Labels, TestContext.Current.CancellationToken);
		IPrintJob? job = await printer.GetJobAsync(jobId, TestContext.Current.CancellationToken);
		PrintJobInfo listed = Assert.Single(await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken));

		// Assert
		Assert.NotNull(job);
		Assert.Equal(PrintJobState.Pending, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		Assert.Equal("Payslip Janssen", listed.Name);
		Assert.Equal(4, files.Length);
		Assert.DoesNotContain("%PDF-", documentFile, StringComparison.Ordinal);
		Assert.DoesNotContain("Janssen", jobFile, StringComparison.Ordinal);
		Assert.DoesNotContain("\"documentKey\"", jobFile, StringComparison.Ordinal);
		Assert.DoesNotContain("\"attributes\"", printerFile, StringComparison.Ordinal);
		Assert.DoesNotContain(second.Log.Entries, entry => entry.Message.Contains("Janssen", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenAWaitingJobWhenCancelledThenItIsAtOnceAndItsDocumentDeleted()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Act
		bool isCancelled = await job.CancelAsync(TestContext.Current.CancellationToken);
		bool isAgain = await job.CancelAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isCancelled);
		Assert.False(isAgain);
		Assert.Equal(PrintJobState.Canceled, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		Assert.Empty(Directory.GetFiles(this.folder.Path, "*.document", SearchOption.AllDirectories));
	}

	[Fact]
	public async Task GivenWhatCantWaitInTheCloudWhenPrintedThenItSaysWhyAndNothingIsKept()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync
		(
			this.folder,
			options =>
			{
				options.MaxDocumentBytes = 200;
				options.MaxJobsPerOffice = 1;
			}
		);

		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		IPrinter printer = await host.Catalog.GetPrinterAsync(CloudPrintingTests.Labels, TestContext.Current.CancellationToken);
		using MemoryStream large = new MemoryStream(new byte[100_000]);
		using MemoryStream png = new MemoryStream([1, 2, 3]);

		// Act
		PrintException tooLarge = await Assert.ThrowsAsync<PrintException>(() => printer.SubmitAsync(PrintContent.FromPdf(large), new PrintOptions(), TestContext.Current.CancellationToken));
		NotSupportedException held = await Assert.ThrowsAsync<NotSupportedException>(() => host.PrintAsync(options: new PrintOptions { Hold = true }, cancellationToken: TestContext.Current.CancellationToken));
		Exception wrongFormat = await Assert.ThrowsAnyAsync<Exception>(() => printer.SubmitAsync(PrintContent.FromPng(png), new PrintOptions(), TestContext.Current.CancellationToken));
		int kept = Directory.GetFiles(this.folder.Path, "*.document", SearchOption.AllDirectories).Length;
		await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		PrintException tooMany = await Assert.ThrowsAsync<PrintException>(() => host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains("200", tooLarge.Message, StringComparison.Ordinal);
		Assert.Contains("hold", held.Message, StringComparison.Ordinal);
		Assert.NotEmpty(wrongFormat.Message);
		Assert.Equal(0, kept);
		Assert.Contains("MaxJobsPerOffice", tooMany.Message, StringComparison.Ordinal);
		Assert.True(large.CanRead, "the caller's stream stays the caller's");
	}

	[Fact]
	public async Task GivenADocumentThatFailsPartwayWhenPrintedThenItsOwnFailureIsThrownAndNothingIsKept()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		IPrinter printer = await host.Catalog.GetPrinterAsync(CloudPrintingTests.Labels, TestContext.Current.CancellationToken);
		using FailingStream document = new FailingStream();

		// Act
		Exception failure = await Assert.ThrowsAnyAsync<Exception>(() => printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions(), TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains("the share went away", failure.ToString(), StringComparison.Ordinal);
		Assert.Empty(await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken));
		Assert.Empty(Directory.GetFiles(this.folder.Path, "*.document*", SearchOption.AllDirectories));
	}

	[Fact]
	public async Task GivenJobsLeftTooLongWhenCleanedUpThenEachEndsAsItShould()
	{
		// Arrange — one never collected, one collected and then not heard of
		ManualTimeProvider clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, clock: clock);
		OfficeClient office = host.Connect();
		await office.ShareAsync("labels", TestContext.Current.CancellationToken);
		IPrintJob collected = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		IPrintJob waiting = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await office.TakeAsync("labels", 1, TestContext.Current.CancellationToken);
		await office.SendAsync(SharpIpp.Protocol.Models.IppOperation.FetchDocument, "labels", OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);

		// Act
		clock.Advance(TimeSpan.FromHours(23));
		await host.Queue.CleanUpAsync(isFirst: false, TestContext.Current.CancellationToken);
		PrintJobState before = (await waiting.GetStatusAsync(TestContext.Current.CancellationToken)).State;
		clock.Advance(TimeSpan.FromHours(2));
		await host.Queue.CleanUpAsync(isFirst: false, TestContext.Current.CancellationToken);
		PrintJobStatus expired = await waiting.GetStatusAsync(TestContext.Current.CancellationToken);
		PrintJobStatus lost = await collected.GetStatusAsync(TestContext.Current.CancellationToken);
		int documents = Directory.GetFiles(this.folder.Path, "*.document", SearchOption.AllDirectories).Length;
		List<PrintJobStatus> watched = await collected.WatchStatusAsync(TimeSpan.FromMilliseconds(10), TestContext.Current.CancellationToken).ToListAsync(TestContext.Current.CancellationToken);
		IReadOnlyList<PrintJobInfo> listed = await (await host.Catalog.GetPrinterAsync(CloudPrintingTests.Labels, TestContext.Current.CancellationToken))
			.GetJobsAsync(new PrintJobQuery { IncludeFinished = true }, TestContext.Current.CancellationToken);
		clock.Advance(TimeSpan.FromDays(8));
		await host.Queue.CleanUpAsync(isFirst: false, TestContext.Current.CancellationToken);
		IPrinter printer = await host.Catalog.GetPrinterAsync(CloudPrintingTests.Labels, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Pending, before);
		Assert.Equal(PrintJobState.Aborted, expired.State);
		Assert.Contains("didn't collect the job", expired.StateMessage, StringComparison.Ordinal);
		Assert.Equal(PrintJobState.Unknown, lost.State);
		Assert.True(lost.IsEndUnknown);
		Assert.True(Assert.Single(watched).IsEndUnknown);
		Assert.True(Assert.Single(listed, job => job.Status.JobId == collected.Id).Status.IsEndUnknown);
		Assert.Equal(0, documents);
		Assert.Null(await printer.GetJobAsync(waiting.Id, TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenAPrinterRemovedByTheApplicationWhenLookedForThenItAndItsJobsAreGone()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync("labels", TestContext.Current.CancellationToken);
		await office.ShareAsync("invoices", TestContext.Current.CancellationToken);
		await host.Connect("utrecht").ShareAsync("labels", TestContext.Current.CancellationToken);
		await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		CloudPrintServer server = host.Services.GetRequiredService<CloudPrintServer>();

		// Act
		bool isRemoved = await server.RemovePrinterAsync(CloudPrintServer.GetPrinterId("Amsterdam", "labels"), TestContext.Current.CancellationToken);
		bool isAgain = await server.RemovePrinterAsync(CloudPrintingTests.Labels, TestContext.Current.CancellationToken);
		int removed = await server.RemoveOfficeAsync("amsterdam", TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isRemoved);
		Assert.False(isAgain);
		Assert.Equal(1, removed);
		Assert.Equal(["cloud:utrecht/labels"], (await host.Catalog.GetPrintersAsync(TestContext.Current.CancellationToken)).Select(printer => printer.Id));
		Assert.Empty(Directory.GetFiles(this.folder.Path, "*.document", SearchOption.AllDirectories));
		await Assert.ThrowsAsync<ArgumentException>(() => server.RemovePrinterAsync("cups:x", TestContext.Current.CancellationToken));
	}

	[Fact]
	public void GivenNoSignInOrNoServerWhenMappedThenItRefusesToStart()
	{
		// Arrange
		WebApplicationBuilder withoutSignIn = WebApplication.CreateSlimBuilder();
		withoutSignIn.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
		withoutSignIn.Services.AddLatiprimereCloudPrintServer(options => options.Directory = this.folder.Path);
		using IDisposable first = withoutSignIn.Build();
		using IDisposable second = WebApplication.CreateSlimBuilder().Build();

		// Act
		InvalidOperationException open = Assert.Throws<InvalidOperationException>(() => ((WebApplication)first).MapLatiprimereCloudPrintOffices());
		InvalidOperationException missing = Assert.Throws<InvalidOperationException>(() => ((WebApplication)second).MapLatiprimereCloudPrintOffices());

		// Assert
		Assert.Contains("AddLatiprimereCloudPrintOfficeSignIn", open.Message, StringComparison.Ordinal);
		Assert.Contains("AddLatiprimereCloudPrintServer", missing.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenSettingsThatArentValidWhenAddedThenItSaysWhich()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();

		// Act, Assert
		Assert.Contains("Directory", Assert.Throws<ArgumentException>(() => services.AddLatiprimereCloudPrintServer(_ => { })).Message, StringComparison.Ordinal);
		Assert.Throws<ArgumentOutOfRangeException>(() => services.AddLatiprimereCloudPrintServer(options => CloudPrintingTests.Set(options, () => options.ExpireAfter = TimeSpan.Zero)));
		Assert.Throws<ArgumentOutOfRangeException>(() => services.AddLatiprimereCloudPrintServer(options => CloudPrintingTests.Set(options, () => options.NotificationWait = TimeSpan.FromHours(1))));
		Assert.Throws<ArgumentOutOfRangeException>(() => services.AddLatiprimereCloudPrintServer(options => CloudPrintingTests.Set(options, () => options.MaxJobsPerOffice = 0)));
		Assert.Contains("OfflineAfter", Assert.Throws<ArgumentException>(() => services.AddLatiprimereCloudPrintServer(options => CloudPrintingTests.Set(options, () => options.OfflineAfter = TimeSpan.FromSeconds(5)))).Message, StringComparison.Ordinal);
		Assert.Empty(services);
	}

	[Fact]
	public void GivenASecretWhenCheckedThenOnlyItMatchesAndItIsntShown()
	{
		// Arrange
		CloudPrintSecret secret = CloudPrintSecret.Create();
		CloudPrintSecret other = CloudPrintSecret.Create();

		// Act, Assert
		Assert.True(CloudPrintSecret.Matches(secret.Secret, [other.Hash, secret.Hash]));
		Assert.False(CloudPrintSecret.Matches(secret.Secret, [other.Hash]));
		Assert.False(CloudPrintSecret.Matches(secret.Hash, [secret.Hash]));
		Assert.False(CloudPrintSecret.Matches(secret.Secret, []));
		Assert.DoesNotContain(secret.Secret, secret.ToString(), StringComparison.Ordinal);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}

	/// <summary>
	/// Reads a printer's or job's file as someone looking for what is in it would: as it is, and with its data decoded
	/// from base64, which would hide text that wasn't encrypted, and can spell a short word by chance.
	/// </summary>
	/// <param name="file">The file's path.</param>
	/// <returns>The file's text, then its data's.</returns>
	private static string ReadStored(string file)
	{
		byte[] json = File.ReadAllBytes(file);
		using JsonDocument document = JsonDocument.Parse(json);

		return Encoding.Latin1.GetString(json) + Encoding.Latin1.GetString(document.RootElement.GetProperty("data").GetBytesFromBase64());
	}

	private static void Set(CloudPrintServerOptions options, Action change)
	{
		options.Directory = "jobs";
		change();
	}
}
