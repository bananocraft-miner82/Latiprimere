using System.IO.Pipelines;
using Latiprimere.CloudPrinting.Server.Storage;
using Latiprimere.Outbox.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Latiprimere.CloudPrinting.Server.Tests.Storage;

/// <summary>
/// Tests for the file store: what is kept over a restart, and what a crash can leave.
/// </summary>
public sealed class CloudPrintFileStoreTests : IDisposable
{
	private const string Office = "amsterdam";
	private const string Printer = "labels";

	private readonly TemporaryFolder folder = new TemporaryFolder();   // The store's folder
	private readonly RecordingLogger logger = new RecordingLogger();   // What it logs

	private string PrinterFolderPath
	{
		get
		{
			return Path.Combine(this.folder.Path, "office-amsterdam", "printer-labels");
		}
	}

	[Fact]
	public async Task GivenAPrinterAndAJobWhenOpenedAgainThenTheyAreThere()
	{
		// Arrange
		StoredCloudJob added;

		using (CloudPrintFileStore store = this.Open())
		{
			Assert.True(await store.SavePrinterAsync(CloudPrintFileStoreTests.CreatePrinter(), TestContext.Current.CancellationToken));
			added = await CloudPrintFileStoreTests.AddJobAsync(store);
		}

		// Act
		using CloudPrintFileStore reopened = this.Open();
		StoredCloudJob? job = await reopened.FindJobAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, added.JobId, TestContext.Current.CancellationToken);
		StoredCloudPrinter printer = Assert.Single(await reopened.GetPrintersAsync(TestContext.Current.CancellationToken));
		using Stream? document = await reopened.OpenDocumentAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, added.Key, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(job);
		Assert.NotNull(document);
		Assert.Equal(added with { Data = job.Data }, job);
		Assert.Equal(added.Data.ToArray(), job.Data.ToArray());
		Assert.Equal(1, printer.Version);
		Assert.Equal(3, document.Length);
		Assert.Empty(this.logger.Entries);
	}

	[Fact]
	public async Task GivenTheLatestJobDeletedWhenOpenedAgainThenItsNumberIsntGivenAgain()
	{
		// Arrange
		using (CloudPrintFileStore store = this.Open())
		{
			await CloudPrintFileStoreTests.AddJobAsync(store);
			StoredCloudJob second = await CloudPrintFileStoreTests.AddJobAsync(store);
			await store.DeleteJobAsync(second.OfficeId, second.PrinterName, second.JobId, TestContext.Current.CancellationToken);
		}

		// Act
		using CloudPrintFileStore reopened = this.Open();
		StoredCloudJob third = await CloudPrintFileStoreTests.AddJobAsync(reopened);

		// Assert
		Assert.Equal(3, third.JobId);
	}

	[Fact]
	public async Task GivenAPrinterDeletedWhenItIsSharedAgainThenItsJobsAreGoneAndNumbersGoOn()
	{
		// Arrange
		using CloudPrintFileStore store = this.Open();
		await store.SavePrinterAsync(CloudPrintFileStoreTests.CreatePrinter(), TestContext.Current.CancellationToken);
		await CloudPrintFileStoreTests.AddJobAsync(store);

		// Act
		await store.DeletePrinterAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, TestContext.Current.CancellationToken);
		IReadOnlyList<StoredCloudJob> jobs = await store.GetJobsAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, includeFinished: true, TestContext.Current.CancellationToken);
		string[] files = Directory.GetFiles(this.PrinterFolderPath);
		IReadOnlyList<StoredCloudPrinter> printers = await store.GetPrintersAsync(TestContext.Current.CancellationToken);
		StoredCloudJob next = await CloudPrintFileStoreTests.AddJobAsync(store);

		// Assert
		Assert.Empty(jobs);
		Assert.Equal("last-number", Path.GetFileName(Assert.Single(files)));
		Assert.Empty(printers);
		Assert.Equal(2, next.JobId);
	}

	[Fact]
	public async Task GivenWhatACrashLeavesWhenOpenedThenItIsRemovedAndWhatCantBeReadIsLeftAndLogged()
	{
		// Arrange
		using (CloudPrintFileStore store = this.Open())
		{
			await CloudPrintFileStoreTests.AddJobAsync(store);
		}

		string orphan = Path.Combine(this.PrinterFolderPath, "orphan.document");
		string half = Path.Combine(this.PrinterFolderPath, "half.job.0.tmp");
		string broken = Path.Combine(this.PrinterFolderPath, "broken.job");
		string brokenDocument = Path.Combine(this.PrinterFolderPath, "broken.document");

		foreach (string path in new[] { orphan, half, broken, brokenDocument })
		{
			await File.WriteAllTextAsync(path, "{", TestContext.Current.CancellationToken);
		}

		// Act
		using CloudPrintFileStore reopened = this.Open();
		IReadOnlyList<StoredCloudJob> jobs = await reopened.GetJobsAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, includeFinished: true, TestContext.Current.CancellationToken);

		// Assert
		Assert.Single(jobs);
		Assert.False(File.Exists(orphan), "a document with no job");
		Assert.False(File.Exists(half), "a file half written");
		Assert.True(File.Exists(broken), "a job that can't be read");
		Assert.True(File.Exists(brokenDocument), "its document");
		(LogLevel level, string message, Exception? _) = Assert.Single(this.logger.Entries);
		Assert.Equal(LogLevel.Warning, level);
		Assert.Contains("broken.job", message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAnOlderVersionWhenSavedThenItIsRefused()
	{
		// Arrange
		using CloudPrintFileStore store = this.Open();
		StoredCloudJob job = await CloudPrintFileStoreTests.AddJobAsync(store);
		StoredCloudJob? saved = await store.SaveJobAsync(job, TestContext.Current.CancellationToken);

		// Act
		StoredCloudJob? late = await store.SaveJobAsync(job, TestContext.Current.CancellationToken);
		bool isPrinterSaved = await store.SavePrinterAsync(CloudPrintFileStoreTests.CreatePrinter() with { Version = 4 }, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(saved);
		Assert.True(saved.Version > job.Version);
		Assert.Null(late);
		Assert.False(isPrinterSaved);
	}

	[Fact]
	public async Task GivenManyChangesAtOnceWhenAddingJobsThenEachHasANumberOfItsOwn()
	{
		// Arrange
		using CloudPrintFileStore store = this.Open();

		// Act
		StoredCloudJob[] jobs = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => Task.Run(() => CloudPrintFileStoreTests.AddJobAsync(store))));

		// Assert
		Assert.Equal(Enumerable.Range(1, 40), jobs.Select(job => job.JobId).Order());
	}

	[Fact]
	public async Task GivenAWaitWhenAJobIsAddedThenItEnds()
	{
		// Arrange
		using CloudPrintFileStore store = this.Open();
		await store.SavePrinterAsync(CloudPrintFileStoreTests.CreatePrinter(), TestContext.Current.CancellationToken);
		int before = await store.WaitForChangeAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, -1, TestContext.Current.CancellationToken);
		Task<int> waiting = store.WaitForChangeAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, before, TestContext.Current.CancellationToken);
		bool wasWaiting = !waiting.IsCompleted;

		// Act
		StoredCloudJob job = await CloudPrintFileStoreTests.AddJobAsync(store);
		int after = await waiting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

		// Assert
		Assert.True(wasWaiting);
		Assert.Equal(job.Version, after);
	}

	[Fact]
	public async Task GivenADocumentBeingReadWhenDeletedThenReadingGoesOn()
	{
		// Arrange
		using CloudPrintFileStore store = this.Open();
		StoredCloudJob job = await CloudPrintFileStoreTests.AddJobAsync(store);
		using Stream? document = await store.OpenDocumentAsync(job.OfficeId, job.PrinterName, job.Key, TestContext.Current.CancellationToken);
		Assert.NotNull(document);

		// Act
		await store.DeleteDocumentAsync(job.OfficeId, job.PrinterName, job.Key, TestContext.Current.CancellationToken);
		using MemoryStream read = new MemoryStream();
		await document.CopyToAsync(read, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([1, 2, 3], read.ToArray());
		Assert.Null(await store.OpenDocumentAsync(job.OfficeId, job.PrinterName, job.Key, TestContext.Current.CancellationToken));
	}

	[Fact]
	public void GivenAFolderInUseWhenOpenedThenItSaysSo()
	{
		// Arrange
		using CloudPrintFileStore store = this.Open();

		// Act
		IOException exception = Assert.Throws<IOException>(this.Open);

		// Assert
		Assert.Contains("another application is using it", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("..")]
	[InlineData("../x")]
	[InlineData("a/b")]
	[InlineData("a\\b")]
	[InlineData("Upper")]
	[InlineData("")]
	public async Task GivenANameThatIsntOneWhenUsedThenItIsRefused(string name)
	{
		// Arrange
		using CloudPrintFileStore store = this.Open();

		// Act, Assert
		await Assert.ThrowsAsync<ArgumentException>(() => store.SavePrinterAsync(CloudPrintFileStoreTests.CreatePrinter() with { PrinterName = name }, TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenADocumentComingInWhenItsPrinterIsDeletedThenThePrinterIsGoneAndTheJobIsRefused()
	{
		// Arrange
		Pipe pipe = new Pipe();
		using CloudPrintFileStore store = this.Open();
		await CloudPrintFileStoreTests.AddJobAsync(store);
		await pipe.Writer.WriteAsync(new byte[] { 1, 2 }, TestContext.Current.CancellationToken);
		Task<StoredCloudJob?> adding = CloudPrintFileStoreTests.AddJobAsync(store, pipe.Reader.AsStream());

		while (Directory.GetFiles(this.PrinterFolderPath, "*.document*").Length < 2)
		{
			await Task.Delay(10, TestContext.Current.CancellationToken);
		}

		// Act
		await store.DeletePrinterAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, TestContext.Current.CancellationToken);
		IReadOnlyList<StoredCloudPrinter> printers = await store.GetPrintersAsync(TestContext.Current.CancellationToken);
		IReadOnlyList<StoredCloudJob> jobs = await store.GetJobsAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, includeFinished: true, TestContext.Current.CancellationToken);
		await pipe.Writer.CompleteAsync();
		StoredCloudJob? added = await adding;

		// Assert
		Assert.Empty(printers);
		Assert.Empty(jobs);
		Assert.Null(added);
	}

	[Fact]
	public async Task GivenAJobLeftBehindByAPrinterThatIsGoneWhenItsNameIsUsedAgainThenTheJobIsntThere()
	{
		// Arrange: as when the application stopped halfway through deleting the printer
		using (CloudPrintFileStore store = this.Open())
		{
			await CloudPrintFileStoreTests.AddJobAsync(store);
		}

		File.Delete(Path.Combine(this.PrinterFolderPath, "printer.json"));

		// Act
		using CloudPrintFileStore reopened = this.Open();
		await reopened.SavePrinterAsync(CloudPrintFileStoreTests.CreatePrinter(), TestContext.Current.CancellationToken);
		IReadOnlyList<StoredCloudJob> jobs = await reopened.GetJobsAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, includeFinished: true, TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(jobs);
		Assert.Empty(Directory.GetFiles(this.PrinterFolderPath, "*.job"));
		Assert.Empty(Directory.GetFiles(this.PrinterFolderPath, "*.document"));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}

	private static StoredCloudPrinter CreatePrinter()
	{
		return new StoredCloudPrinter { OfficeId = CloudPrintFileStoreTests.Office, PrinterName = CloudPrintFileStoreTests.Printer, Data = new byte[] { 9, 9 } };
	}

	private static async Task<StoredCloudJob> AddJobAsync(CloudPrintFileStore store)
	{
		// Refused if it is there already
		await store.SavePrinterAsync(CloudPrintFileStoreTests.CreatePrinter(), TestContext.Current.CancellationToken);
		StoredCloudJob? added = await CloudPrintFileStoreTests.AddJobAsync(store, new MemoryStream([1, 2, 3]));
		Assert.NotNull(added);

		return added;
	}

	private static async Task<StoredCloudJob?> AddJobAsync(CloudPrintFileStore store, Stream content)
	{
		string key = Guid.NewGuid().ToString("N");
		using Stream document = content;
		await store.AddDocumentAsync(CloudPrintFileStoreTests.Office, CloudPrintFileStoreTests.Printer, key, document, TestContext.Current.CancellationToken);

		return await store.AddJobAsync
		(
			new StoredCloudJob
			{
				OfficeId    = CloudPrintFileStoreTests.Office,
				PrinterName = CloudPrintFileStoreTests.Printer,
				Key         = key,
				IsFinished  = false,
				ChangedAt   = new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero),
				Data        = new byte[] { 4, 5, 6 }
			},
			TestContext.Current.CancellationToken
		);
	}

	private CloudPrintFileStore Open()
	{
		return CloudPrintFileStore.Open(this.folder.Path, this.logger);
	}
}
