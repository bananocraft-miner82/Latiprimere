using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Latiprimere.Outbox.Storage;
using Latiprimere.Outbox.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Outbox.Tests.Storage;

public sealed class OutboxStoreTests : IDisposable
{
	private const string PrinterId = "ipp:ipp://192.0.2.10/ipp/print";                      // A printer that is off

	private readonly TemporaryFolder folder = new TemporaryFolder();                          // The outbox's folder
	private readonly ManualTimeProvider clock = new ManualTimeProvider(new DateTimeOffset(2026, 12, 24, 8, 30, 0, TimeSpan.Zero));

	[Fact]
	public async Task GivenAJobWhenAddedAndTheStoreOpenedAgainThenItIsThereWithItsDocumentsAndOptions()
	{
		// Arrange — a PDF read from part way along, as PrintContent reads from the stream's position, and UTF-16 text
		byte[] pdf = Encoding.ASCII.GetBytes("junk%PDF-1.7 pages");
		using MemoryStream pdfStream = new MemoryStream(pdf) { Position = 4 };
		OutboxJobRecord added;

		using (OutboxStore store = this.Open())
		{
			// Act
			added = await store.AddAsync
			(
				OutboxStoreTests.PrinterId,
				[PrintContent.FromText("Cover sheet"), PrintContent.FromPdf(pdfStream)],
				OutboxJobFileTests.EveryOption,
				reference: "https://print.example.com/labels#7",
				TestContext.Current.CancellationToken
			);
		}

		using OutboxStore reopened = this.Open();
		OutboxJobRecord loaded = Assert.Single(reopened.Load());

		// Assert
		Assert.Equal(added.Id, loaded.Id);
		Assert.Equal("https://print.example.com/labels#7", loaded.Reference);
		Assert.Equal(OutboxRecordState.Waiting, loaded.State);
		Assert.Equal(OutboxStoreTests.PrinterId, loaded.PrinterId);
		Assert.Equal(this.clock.GetUtcNow(), loaded.QueuedAt);
		Assert.Equal(OutboxJobFileTests.EveryOption.Copies, loaded.Options.Copies);
		Assert.Equal([DocumentFormat.Text, DocumentFormat.Pdf], loaded.Documents.Select(document => document.Format));

		PrintContent text = reopened.OpenDocument(loaded, 0);
		PrintContent copy = reopened.OpenDocument(loaded, 1);

		using (text.Content)
		using (copy.Content)
		{
			Assert.Equal(DocumentFormat.Text, text.Format);
			Assert.NotNull(text.TextEncoding);
			Assert.Equal("Cover sheet", new StreamReader(text.Content, text.TextEncoding).ReadToEnd());
			Assert.True(copy.Content.CanSeek, "a document can be sent again from its start");
			Assert.Equal(pdf[4..], OutboxStoreTests.ReadAll(copy.Content));
		}
	}

	[Fact]
	public async Task GivenAStreamThatCantSeekWhenAddedThenItIsCopiedAndTheCallerCanDisposeIt()
	{
		// Arrange
		using OutboxStore store = this.Open();
		byte[] data = [0x1B, 0x40, 0x0A];
		OutboxJobRecord added;

		using (ForwardOnlyStream stream = new ForwardOnlyStream(data))
		{
			// Act
			added = await store.AddAsync(OutboxStoreTests.PrinterId, [PrintContent.FromRaw(stream)], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken);
		}

		// Assert
		PrintContent document = store.OpenDocument(added, 0);

		using (document.Content)
		{
			Assert.Equal(data, OutboxStoreTests.ReadAll(document.Content));
		}
	}

	[Fact]
	public async Task GivenJobsAddedOverTwoOpeningsWhenLoadedThenTheyAreInTheOrderQueued()
	{
		// Arrange
		List<string> ids = [];

		using (OutboxStore first = this.Open())
		{
			ids.Add((await OutboxStoreTests.AddAsync(first)).Id);
			ids.Add((await OutboxStoreTests.AddAsync(first)).Id);
		}

		using OutboxStore second = this.Open();
		ids.Add((await OutboxStoreTests.AddAsync(second)).Id);

		// Act
		IReadOnlyList<OutboxJobRecord> loaded = second.Load();

		// Assert
		Assert.Equal(ids, loaded.Select(record => record.Id));
		Assert.True(loaded[0].Sequence < loaded[1].Sequence && loaded[1].Sequence < loaded[2].Sequence, "each later job has a later place");
	}

	[Fact]
	public async Task GivenAJobsNewStateWhenSavedThenTheStoreOpenedAgainReadsIt()
	{
		// Arrange
		OutboxJobRecord added;

		using (OutboxStore store = this.Open())
		{
			added = await OutboxStoreTests.AddAsync(store);

			// Act
			await store.SaveAsync(added with { State = OutboxRecordState.Sending, Attempts = 1, LastAttemptAt = this.clock.GetUtcNow() }, TestContext.Current.CancellationToken);
		}

		// Assert
		using OutboxStore reopened = this.Open();
		OutboxJobRecord loaded = Assert.Single(reopened.Load());
		Assert.Equal(OutboxRecordState.Sending, loaded.State);
		Assert.Equal(1, loaded.Attempts);
	}

	[Fact]
	public void GivenAnOutboxUsingTheFolderWhenASecondOpensItThenItIsRefusedUntilTheFirstIsDisposed()
	{
		// Arrange
		OutboxStore first = this.Open();

		// Act
		IOException exception = Assert.Throws<IOException>(() => this.Open());
		first.Dispose();
		using OutboxStore second = this.Open();

		// Assert
		Assert.Contains(this.folder.Path, exception.Message, StringComparison.Ordinal);
		Assert.Contains("in use by another outbox", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAJobLeftHalfWrittenByACrashWhenTheStoreOpensThenItIsRemovedAndNotLoaded()
	{
		// Arrange — a job folder still being written, and a state that was being saved, when the process stopped
		OutboxJobRecord kept;

		using (OutboxStore store = this.Open())
		{
			kept = await OutboxStoreTests.AddAsync(store);
		}

		string jobs = Path.Combine(this.folder.Path, OutboxStore.JobsFolderName);
		string partial = Path.Combine(jobs, "0193f2a4c1d87b3e9f4a2b6c8d0e1f99" + OutboxStore.PartialSuffix);
		Directory.CreateDirectory(partial);
		File.WriteAllText(Path.Combine(partial, "document-0"), "half a PDF");
		File.WriteAllText(Path.Combine(jobs, kept.Id, OutboxStore.JobFileName + ".0193f2.tmp"), "{\"format\":");

		// Act
		using OutboxStore reopened = this.Open();
		IReadOnlyList<OutboxJobRecord> loaded = reopened.Load();

		// Assert
		Assert.Equal(kept.Id, Assert.Single(loaded).Id);
		Assert.False(Directory.Exists(partial), "the half-written job is removed");
		Assert.Empty(Directory.GetFiles(Path.Combine(jobs, kept.Id), "*.tmp"));
	}

	[Fact]
	public async Task GivenAJobFileThatCantBeReadWhenLoadedThenTheOthersAreLoadedAndItIsLoggedAndLeft()
	{
		// Arrange
		RecordingLoggerFactory logs = new RecordingLoggerFactory();
		string damaged;
		OutboxJobRecord kept;

		using (OutboxStore store = this.Open())
		{
			damaged = (await OutboxStoreTests.AddAsync(store)).Id;
			kept = await OutboxStoreTests.AddAsync(store);
		}

		string damagedFile = Path.Combine(this.folder.Path, OutboxStore.JobsFolderName, damaged, OutboxStore.JobFileName);
		File.WriteAllText(damagedFile, "{\"format\":\"latiprimere-outbox-job\",");

		// Act
		using OutboxStore reopened = this.Open(logs.CreateLogger("test"));
		IReadOnlyList<OutboxJobRecord> loaded = reopened.Load();

		// Assert
		Assert.Equal(kept.Id, Assert.Single(loaded).Id);
		Assert.True(File.Exists(damagedFile), "left for someone to look at");
		Assert.Contains(logs.Logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains(damaged, StringComparison.Ordinal));
	}

	[Theory]
	[InlineData("ReleasePin")]
	[InlineData("AccountId")]
	[InlineData("AccountingUserId")]
	[InlineData("Password")]
	public async Task GivenAJobWithASecretWhenAddedThenItIsRefusedNamingItAndNothingIsWritten(string secret)
	{
		// Arrange — the setting provided by InlineData above
		using OutboxStore store = this.Open();
		using MemoryStream pdf = new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7"));
		PrintContent content = secret == "Password" ? PrintContent.FromPdf(pdf, "open-sesame") : PrintContent.FromPdf(pdf);
		PrintOptions options = secret switch
		{
			"ReleasePin"       => new PrintOptions { ReleasePin = "4321" },
			"AccountId"        => new PrintOptions { AccountId = "sales" },
			"AccountingUserId" => new PrintOptions { AccountingUserId = "pat" },
			_                  => PrintOptions.Default
		};

		// Act
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(() => store.AddAsync(OutboxStoreTests.PrinterId, [content], options, reference: null, TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains(secret, exception.Message, StringComparison.Ordinal);
		Assert.Empty(store.Load());
		Assert.Empty(Directory.GetDirectories(Path.Combine(this.folder.Path, OutboxStore.JobsFolderName)));
	}

	[Theory]
	[InlineData("ipp:job-password")]
	[InlineData("cups:job-password")]
	[InlineData("ipp:job-account-id")]
	[InlineData("cups:job-accounting-user-id")]
	public async Task GivenASecretAsAVendorOptionWhenAddedThenItIsRefusedNamingItAndNothingIsWritten(string key)
	{
		// Arrange — the vendor option provided by InlineData above, which IPP and CUPS send as the PIN or account
		using OutboxStore store = this.Open();
		using MemoryStream pdf = new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7"));
		PrintOptions options = new PrintOptions { VendorOptions = new Dictionary<string, string>(StringComparer.Ordinal) { [key] = "4321" } };

		// Act
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(() => store.AddAsync(OutboxStoreTests.PrinterId, [PrintContent.FromPdf(pdf)], options, reference: null, TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains(key, exception.Message, StringComparison.Ordinal);
		Assert.Empty(store.Load());
		Assert.Empty(Directory.GetDirectories(Path.Combine(this.folder.Path, OutboxStore.JobsFolderName)));
	}

	[Fact]
	public async Task GivenAVendorOptionThatIsNoSecretWhenAddedThenItIsKept()
	{
		// Arrange
		using OutboxStore store = this.Open();
		using MemoryStream pdf = new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7"));
		PrintOptions options = new PrintOptions { VendorOptions = new Dictionary<string, string>(StringComparer.Ordinal) { ["ipp:job-password-encryption"] = "none", ["cups:media-type"] = "labels" } };

		// Act
		OutboxJobRecord record = await store.AddAsync(OutboxStoreTests.PrinterId, [PrintContent.FromPdf(pdf)], options, reference: null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, Assert.Single(store.Load()).Options.VendorOptions.Count);
		Assert.Equal(record.Id, store.Load()[0].Id);
	}

	[Fact]
	public async Task GivenNoDocumentsOrTheSameOneTwiceWhenAddedThenItIsRefused()
	{
		// Arrange
		using OutboxStore store = this.Open();
		PrintContent once = PrintContent.FromText("Once");

		// Act and assert
		await Assert.ThrowsAsync<ArgumentException>(() => store.AddAsync(OutboxStoreTests.PrinterId, [], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken));
		await Assert.ThrowsAsync<ArgumentException>(() => store.AddAsync(OutboxStoreTests.PrinterId, [once, once], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken));
		await Assert.ThrowsAsync<ArgumentException>(() => store.AddAsync(" ", [once], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken));
		Assert.Empty(store.Load());
	}

	[Fact]
	public async Task GivenAFinishedJobWhenItsDocumentsAreDeletedThenItsRecordIsKept()
	{
		// Arrange
		using OutboxStore store = this.Open();
		OutboxJobRecord sent = await OutboxStoreTests.AddAsync(store) with { State = OutboxRecordState.Sent, FinishedAt = this.clock.GetUtcNow() };
		await store.SaveAsync(sent, TestContext.Current.CancellationToken);

		// Act
		store.DeleteDocuments(sent);

		// Assert
		string jobFolder = Path.Combine(this.folder.Path, OutboxStore.JobsFolderName, sent.Id);
		Assert.Equal([OutboxStore.JobFileName], Directory.GetFiles(jobFolder).Select(Path.GetFileName));
		Assert.Equal(OutboxRecordState.Sent, Assert.Single(store.Load()).State);
	}

	[Fact]
	public async Task GivenAFinishedJobWhoseDocumentsACrashLeftWhenLoadedThenTheyAreDeleted()
	{
		// Arrange — saved as sent, then the process stopped before deleting its documents
		OutboxJobRecord sent;

		using (OutboxStore store = this.Open())
		{
			sent = await OutboxStoreTests.AddAsync(store) with { State = OutboxRecordState.Sent, FinishedAt = this.clock.GetUtcNow() };
			await store.SaveAsync(sent, TestContext.Current.CancellationToken);
		}

		// Act
		using OutboxStore reopened = this.Open();
		_ = reopened.Load();

		// Assert
		Assert.Equal([OutboxStore.JobFileName], Directory.GetFiles(Path.Combine(this.folder.Path, OutboxStore.JobsFolderName, sent.Id)).Select(Path.GetFileName));
	}

	[Fact]
	public async Task GivenFinishedAndWaitingJobsWhenPurgedThenOnlyThoseFinishedLongerAgoThanTheTimeKeptAreDeleted()
	{
		// Arrange
		using OutboxStore store = this.Open();
		OutboxJobRecord old = await OutboxStoreTests.AddAsync(store) with { State = OutboxRecordState.Failed, FinishedAt = this.clock.GetUtcNow() };
		await store.SaveAsync(old, TestContext.Current.CancellationToken);
		this.clock.Advance(TimeSpan.FromDays(6));
		OutboxJobRecord recent = await OutboxStoreTests.AddAsync(store) with { State = OutboxRecordState.Sent, FinishedAt = this.clock.GetUtcNow() };
		await store.SaveAsync(recent, TestContext.Current.CancellationToken);
		OutboxJobRecord unknown = await OutboxStoreTests.AddAsync(store) with { State = OutboxRecordState.Unknown };
		await store.SaveAsync(unknown, TestContext.Current.CancellationToken);
		OutboxJobRecord waiting = await OutboxStoreTests.AddAsync(store);
		this.clock.Advance(TimeSpan.FromDays(1) + TimeSpan.FromSeconds(1));

		// Act
		int purged = store.Purge(TimeSpan.FromDays(7));

		// Assert
		Assert.Equal(1, purged);
		Assert.Equal([recent.Id, unknown.Id, waiting.Id], store.Load().Select(record => record.Id));
		Assert.False(Directory.Exists(Path.Combine(this.folder.Path, OutboxStore.JobsFolderName, old.Id)));
	}

	[Fact]
	public void GivenAFolderThatDoesNotExistWhenOpenedThenOnlyTheCurrentUserCanUseIt()
	{
		// Arrange and act
		using OutboxStore store = this.Open();

		// Assert
		if (OperatingSystem.IsWindows())
		{
			OutboxStoreTests.AssertOnlyTheCurrentUserCanUse(this.folder.Path);
		}
		else
		{
			Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(this.folder.Path));
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}

	/// <summary>
	/// Checks that a folder's access list gives the current user alone access, inheriting nothing.
	/// </summary>
	/// <param name="path">The folder.</param>
	[SupportedOSPlatform("windows")]
	private static void AssertOnlyTheCurrentUserCanUse(string path)
	{
		DirectorySecurity security = new DirectoryInfo(path).GetAccessControl();
		AuthorizationRuleCollection rules = security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier));
		SecurityIdentifier user = WindowsIdentity.GetCurrent().User!;

		Assert.True(security.AreAccessRulesProtected, "nothing is inherited from the folder above");
		Assert.All(rules.Cast<FileSystemAccessRule>(), rule => Assert.Equal(user, rule.IdentityReference));
		Assert.NotEmpty(rules);
	}

	/// <summary>
	/// Reads a stream to its end.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <returns>What it held.</returns>
	private static byte[] ReadAll(Stream stream)
	{
		using MemoryStream copy = new MemoryStream();
		stream.CopyTo(copy);

		return copy.ToArray();
	}

	/// <summary>
	/// Opens the test's outbox folder.
	/// </summary>
	/// <param name="logger">Where it logs, or <see langword="null"/> for nowhere.</param>
	/// <returns>The store.</returns>
	private OutboxStore Open(ILogger? logger = null)
	{
		return OutboxStore.Open(this.folder.Path, logger ?? NullLogger.Instance, this.clock);
	}

	/// <summary>
	/// Adds a job of one text document.
	/// </summary>
	/// <param name="store">The store.</param>
	/// <returns>The job.</returns>
	private static Task<OutboxJobRecord> AddAsync(OutboxStore store)
	{
		return store.AddAsync(OutboxStoreTests.PrinterId, [PrintContent.FromText("Page")], PrintOptions.Default, reference: null, TestContext.Current.CancellationToken);
	}
}
