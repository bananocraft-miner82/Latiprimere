using System.Globalization;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Latiprimere.Outbox.Resources;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Outbox.Storage;

/// <summary>
/// The outbox's folder: one folder for each job, with its <c>job.json</c> and its documents, written so a crash
/// leaves either the whole job or nothing, and held by a lock file so one outbox at a time uses it (ADR 0088).
/// </summary>
/// <remarks>
/// <code>
/// outbox.lock
/// jobs/&lt;id&gt;/job.json
/// jobs/&lt;id&gt;/document-0, document-1, ...
/// jobs/&lt;id&gt;.partial/                a job being added: removed when the store opens
/// jobs/&lt;id&gt;/job.json.&lt;n&gt;.tmp       a state being saved: removed when the store opens
/// </code>
/// A new folder is created readable by the current user only: on Windows with an access list of its own that
/// inherits nothing, elsewhere with mode 700. A folder that exists is used as it is.
/// </remarks>
internal sealed class OutboxStore : IDisposable
{
	/// <summary>
	/// The lock file's name.
	/// </summary>
	internal const string LockFileName = "outbox.lock";

	/// <summary>
	/// The name of the folder of jobs.
	/// </summary>
	internal const string JobsFolderName = "jobs";

	/// <summary>
	/// The name of a job's file.
	/// </summary>
	internal const string JobFileName = "job.json";

	/// <summary>
	/// The ending of a job folder that is still being written.
	/// </summary>
	internal const string PartialSuffix = ".partial";

	private const string DocumentPrefix = "document-";                    // A document's file, before its place
	private const string TemporarySuffix = ".tmp";                        // A job file being saved

	private const UnixFileMode FolderMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
	private const UnixFileMode FileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

	private static readonly HashSet<string> IppPrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ipp:", "cups:" }; // The vendor option prefixes IPP and CUPS read
	private static readonly HashSet<string> SecretAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "job-password", "job-account-id", "job-accounting-user-id" }; // IPP's attributes for a PIN or an account

	private readonly FileStream lockFile;                                  // Held open, shared with no one, while in use
	private readonly string jobsFolder;                                    // Where the jobs' folders are
	private readonly ILogger logger;                                       // Where to log
	private readonly TimeProvider timeProvider;                            // The clock
	private long lastSequence;                                             // The latest job's place
	private int isDisposed;                                                // 1 once disposed

	/// <summary>
	/// Initialises a new instance of the <see cref="OutboxStore"/> class.
	/// </summary>
	/// <param name="directory">The outbox's folder.</param>
	/// <param name="lockFile">Its lock, held.</param>
	/// <param name="logger">Where to log.</param>
	/// <param name="timeProvider">The clock.</param>
	private OutboxStore(string directory, FileStream lockFile, ILogger logger, TimeProvider timeProvider)
	{
		this.Directory = directory;
		this.lockFile = lockFile;
		this.jobsFolder = Path.Combine(directory, OutboxStore.JobsFolderName);
		this.logger = logger;
		this.timeProvider = timeProvider;
	}

	/// <summary>
	/// Gets the outbox's folder.
	/// </summary>
	public string Directory { get; }

	/// <summary>
	/// Opens the outbox's folder, creating it, readable by the current user only, if it doesn't exist, and takes its
	/// lock. Jobs left half-written by a crash are removed.
	/// </summary>
	/// <param name="directory">The folder.</param>
	/// <param name="logger">Where to log.</param>
	/// <param name="timeProvider">The clock.</param>
	/// <returns>The store, holding the lock until disposed.</returns>
	/// <exception cref="IOException">Another outbox, in this process or another, has the folder.</exception>
	public static OutboxStore Open(string directory, ILogger logger, TimeProvider timeProvider)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(directory);
		ArgumentNullException.ThrowIfNull(logger);
		ArgumentNullException.ThrowIfNull(timeProvider);

		string folder = Path.GetFullPath(directory);

		if (!System.IO.Directory.Exists(folder))
		{
			OutboxStore.CreateFolderForCurrentUser(folder);
		}

		FileStream lockFile;

		try
		{
			lockFile = new FileStream(Path.Combine(folder, OutboxStore.LockFileName), System.IO.FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
		}
		catch (IOException exception)
		{
			throw new IOException(ExceptionMessages.FormatOutboxInUse(folder), exception);
		}

		OutboxStore store = new OutboxStore(folder, lockFile, logger, timeProvider);

		try
		{
			store.Prepare();
		}
		catch
		{
			store.Dispose();

			throw;
		}

		return store;
	}

	/// <summary>
	/// Reads every job in the folder, in the order they were queued. A job that can't be read is logged and left
	/// where it is; a finished job's documents left by a crash are deleted.
	/// </summary>
	/// <returns>The jobs.</returns>
	public IReadOnlyList<OutboxJobRecord> Load()
	{
		this.ThrowIfDisposed();

		List<OutboxJobRecord> records = this.ReadAll(logUnreadable: true);

		foreach (OutboxJobRecord record in records.Where(record => record.IsFinished))
		{
			this.DeleteDocuments(record);
		}

		return records;
	}

	/// <summary>
	/// Adds a job: copies its documents, from each stream's position to its end, and writes it. It is in the folder
	/// only once all of it is on disk.
	/// </summary>
	/// <param name="printerId">The printer it is for.</param>
	/// <param name="documents">Its documents.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="cancellationToken">A token to stop; nothing is left behind.</param>
	/// <returns>The job, waiting.</returns>
	/// <exception cref="ArgumentException">The printer ID is empty, there are no documents, or one is given
	/// twice.</exception>
	/// <exception cref="NotSupportedException">The job has a secret that would be kept on disk: a PDF's password, a
	/// release PIN or an account.</exception>
	public async Task<OutboxJobRecord> AddAsync(string printerId, IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(printerId);
		ArgumentNullException.ThrowIfNull(documents);
		ArgumentNullException.ThrowIfNull(options);
		this.ThrowIfDisposed();
		OutboxStore.CheckDocuments(documents);
		OutboxStore.RefuseSecrets(documents, options);

		DateTimeOffset now = this.timeProvider.GetUtcNow();
		OutboxJobRecord record = new OutboxJobRecord
		{
			Id        = Guid.CreateVersion7(now).ToString("N", CultureInfo.InvariantCulture),
			Sequence  = Interlocked.Increment(ref this.lastSequence),
			PrinterId = printerId,
			Options   = options,
			Documents = documents.Select(document => new OutboxDocumentRecord(document.Format, document.TextEncoding?.WebName)).ToList(),
			QueuedAt  = now
		};

		// Written to a folder of its own, renamed once all of it is on disk, so a crash leaves all of it or nothing
		string partial = Path.Combine(this.jobsFolder, record.Id + OutboxStore.PartialSuffix);
		System.IO.Directory.CreateDirectory(partial);

		try
		{
			for (int index = 0; index < documents.Count; index++)
			{
				FileStream file = OutboxStore.CreateFile(Path.Combine(partial, OutboxStore.DocumentPrefix + index.ToString(CultureInfo.InvariantCulture)));

				await using (file.ConfigureAwait(false))
				{
					await documents[index].Content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
					file.Flush(flushToDisk: true);
				}
			}

			await OutboxStore.WriteFileAsync(Path.Combine(partial, OutboxStore.JobFileName), OutboxJobFile.Write(record), cancellationToken).ConfigureAwait(false);
			System.IO.Directory.Move(partial, this.GetJobFolder(record));
		}
		catch
		{
			this.TryDelete(partial);

			throw;
		}

		return record;
	}

	/// <summary>
	/// Writes a job's new state, replacing its file at once, so a crash leaves the old state or the new.
	/// </summary>
	/// <param name="record">The job.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is on disk.</returns>
	public async Task SaveAsync(OutboxJobRecord record, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(record);
		this.ThrowIfDisposed();

		string jobFile = Path.Combine(this.GetJobFolder(record), OutboxStore.JobFileName);
		string temporary = $"{jobFile}.{Guid.NewGuid():N}{OutboxStore.TemporarySuffix}";

		try
		{
			await OutboxStore.WriteFileAsync(temporary, OutboxJobFile.Write(record), cancellationToken).ConfigureAwait(false);
			File.Move(temporary, jobFile, overwrite: true);
		}
		catch
		{
			this.TryDelete(temporary);

			throw;
		}
	}

	/// <summary>
	/// Opens one of a job's documents, to send it.
	/// </summary>
	/// <param name="record">The job.</param>
	/// <param name="index">The document's place in the job.</param>
	/// <returns>The document, on a seekable stream the caller disposes.</returns>
	public PrintContent OpenDocument(OutboxJobRecord record, int index)
	{
		ArgumentNullException.ThrowIfNull(record);
		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, record.Documents.Count);
		this.ThrowIfDisposed();

		OutboxDocumentRecord document = record.Documents[index];
		string path = Path.Combine(this.GetJobFolder(record), OutboxStore.DocumentPrefix + index.ToString(CultureInfo.InvariantCulture));
		FileStream stream = new FileStream(path, System.IO.FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 81920, useAsync: true);

		try
		{
			return document.Format switch
			{
				DocumentFormat.Pdf  => PrintContent.FromPdf(stream),
				DocumentFormat.Raw  => PrintContent.FromRaw(stream),
				DocumentFormat.Jpeg => PrintContent.FromJpeg(stream),
				DocumentFormat.Png  => PrintContent.FromPng(stream),
				DocumentFormat.Text => PrintContent.FromText(stream, Encoding.GetEncoding(document.TextEncoding ?? Encoding.UTF8.WebName)),
				_                   => throw new InvalidOperationException($"No document of format {document.Format} can be read.")
			};
		}
		catch
		{
			stream.Dispose();

			throw;
		}
	}

	/// <summary>
	/// Deletes a job's documents, once it no longer needs them, keeping its record.
	/// </summary>
	/// <param name="record">The job.</param>
	public void DeleteDocuments(OutboxJobRecord record)
	{
		ArgumentNullException.ThrowIfNull(record);
		this.ThrowIfDisposed();

		string folder = this.GetJobFolder(record);

		if (!System.IO.Directory.Exists(folder))
		{
			return;
		}

		foreach (string document in System.IO.Directory.EnumerateFiles(folder, OutboxStore.DocumentPrefix + "*"))
		{
			this.TryDelete(document);
		}
	}

	/// <summary>
	/// Deletes the jobs that finished longer ago than a time.
	/// </summary>
	/// <param name="keepFinishedFor">How long a finished job is kept.</param>
	/// <returns>How many were deleted.</returns>
	public int Purge(TimeSpan keepFinishedFor)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(keepFinishedFor, TimeSpan.Zero);
		this.ThrowIfDisposed();

		DateTimeOffset before = this.timeProvider.GetUtcNow() - keepFinishedFor;
		int purged = 0;

		foreach (OutboxJobRecord record in this.ReadAll(logUnreadable: false))
		{
			if (record.IsFinished && record.FinishedAt is DateTimeOffset finished && finished <= before && this.TryDelete(this.GetJobFolder(record)))
			{
				purged++;
			}
		}

		if (purged > 0)
		{
			OutboxLog.JobsPurged(this.logger, purged, keepFinishedFor);
		}

		return purged;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (Interlocked.Exchange(ref this.isDisposed, 1) == 0)
		{
			this.lockFile.Dispose();
		}
	}

	/// <summary>
	/// Refuses a list of documents with none in it, a <see langword="null"/>, or the same document or stream twice.
	/// </summary>
	/// <param name="documents">The documents.</param>
	/// <exception cref="ArgumentException">The list is refused.</exception>
	private static void CheckDocuments(IReadOnlyList<PrintContent> documents)
	{
		if (documents.Count == 0)
		{
			throw new ArgumentException(ExceptionMessages.NoDocuments, nameof(documents));
		}

		HashSet<object> seen = new HashSet<object>(ReferenceEqualityComparer.Instance);

		foreach (PrintContent? document in documents)
		{
			ArgumentNullException.ThrowIfNull(document, nameof(documents));

			if (!seen.Add(document) || !seen.Add(document.Content))
			{
				throw new ArgumentException(ExceptionMessages.DocumentGivenTwice, nameof(documents));
			}
		}
	}

	/// <summary>
	/// Refuses a job with a secret, which would be kept on disk (ADR 0088, Q5).
	/// </summary>
	/// <param name="documents">The job's documents.</param>
	/// <param name="options">The job's settings.</param>
	/// <exception cref="NotSupportedException">The job has one.</exception>
	private static void RefuseSecrets(IReadOnlyList<PrintContent> documents, PrintOptions options)
	{
		string? secret = documents.Any(document => document.Password is not null) ? $"{nameof(PrintContent)}.{nameof(PrintContent.Password)}"
						: options.ReleasePin is not null ? $"{nameof(PrintOptions)}.{nameof(PrintOptions.ReleasePin)}"
						: options.AccountId is not null ? $"{nameof(PrintOptions)}.{nameof(PrintOptions.AccountId)}"
						: options.AccountingUserId is not null ? $"{nameof(PrintOptions)}.{nameof(PrintOptions.AccountingUserId)}"
						: options.VendorOptions.Keys.FirstOrDefault(OutboxStore.IsSecretVendorOption) is string key ? $"{nameof(PrintOptions)}.{nameof(PrintOptions.VendorOptions)}[\"{key}\"]"
						: null;

		if (secret is not null)
		{
			throw new NotSupportedException(ExceptionMessages.FormatSecretNotQueued(secret));
		}
	}

	/// <summary>
	/// Checks whether a vendor option carries what <see cref="PrintOptions.ReleasePin"/>, <see cref="PrintOptions.AccountId"/>
	/// or <see cref="PrintOptions.AccountingUserId"/> would: IPP's and CUPS's own attribute for each, which they send as
	/// given (ADR 0088).
	/// </summary>
	/// <param name="key">The option's key, such as <c>ipp:job-password</c>.</param>
	/// <returns>Whether it is one of them.</returns>
	private static bool IsSecretVendorOption(string key)
	{
		int colon = key.IndexOf(':', StringComparison.Ordinal);

		return colon > 0
			&& OutboxStore.IppPrefixes.Contains(key[..(colon + 1)])
			&& OutboxStore.SecretAttributes.Contains(key[(colon + 1)..]);
	}

	/// <summary>
	/// Creates the outbox's folder, and any above it, so only the current user can use it.
	/// </summary>
	/// <param name="folder">The folder.</param>
	private static void CreateFolderForCurrentUser(string folder)
	{
		string? parent = Path.GetDirectoryName(folder);

		if (parent is not null)
		{
			System.IO.Directory.CreateDirectory(parent);
		}

		if (OperatingSystem.IsWindows())
		{
			OutboxStore.CreateFolderForCurrentUserOnWindows(folder);
		}
		else
		{
			System.IO.Directory.CreateDirectory(folder, OutboxStore.FolderMode);
		}
	}

	/// <summary>
	/// Creates a folder on Windows whose access list gives the current user alone full control, inheriting nothing
	/// from the folder above, and passing it on to everything inside.
	/// </summary>
	/// <param name="folder">The folder.</param>
	[SupportedOSPlatform("windows")]
	private static void CreateFolderForCurrentUserOnWindows(string folder)
	{
		using WindowsIdentity identity = WindowsIdentity.GetCurrent();
		SecurityIdentifier user = identity.User ?? throw new InvalidOperationException("The current user has no security identifier.");

		DirectorySecurity security = new DirectorySecurity();
		security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
		security.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));

		new DirectoryInfo(folder).Create(security);
	}

	/// <summary>
	/// Creates a new file, readable by the current user only where the system has modes.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <returns>The file, open for writing.</returns>
	private static FileStream CreateFile(string path)
	{
		FileStreamOptions options = new FileStreamOptions
		{
			Mode       = System.IO.FileMode.CreateNew,
			Access     = FileAccess.Write,
			Share      = FileShare.None,
			Options    = FileOptions.Asynchronous,
			BufferSize = 81920
		};

		if (!OperatingSystem.IsWindows())
		{
			options.UnixCreateMode = OutboxStore.FileMode;
		}

		return new FileStream(path, options);
	}

	/// <summary>
	/// Writes a new file and flushes it to the disk.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <param name="bytes">What it holds.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is on disk.</returns>
	private static async Task WriteFileAsync(string path, byte[] bytes, CancellationToken cancellationToken)
	{
		FileStream file = OutboxStore.CreateFile(path);

		await using (file.ConfigureAwait(false))
		{
			await file.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
			file.Flush(flushToDisk: true);
		}
	}

	/// <summary>
	/// Readies the folder once it is locked: removes what a crash left half-written, and finds the latest job's place.
	/// </summary>
	private void Prepare()
	{
		System.IO.Directory.CreateDirectory(this.jobsFolder);

		foreach (string partial in System.IO.Directory.EnumerateDirectories(this.jobsFolder, "*" + OutboxStore.PartialSuffix))
		{
			if (this.TryDelete(partial))
			{
				OutboxLog.PartialJobRemoved(this.logger, partial);
			}
		}

		foreach (string temporary in System.IO.Directory.EnumerateFiles(this.jobsFolder, OutboxStore.JobFileName + ".*" + OutboxStore.TemporarySuffix, SearchOption.AllDirectories))
		{
			this.TryDelete(temporary);
		}

		this.lastSequence = this.ReadAll(logUnreadable: false).Select(record => record.Sequence).DefaultIfEmpty(0).Max();
	}

	/// <summary>
	/// Reads every job that can be read, in the order they were queued.
	/// </summary>
	/// <param name="logUnreadable">Whether to log a job that can't be read.</param>
	/// <returns>The jobs.</returns>
	private List<OutboxJobRecord> ReadAll(bool logUnreadable)
	{
		List<OutboxJobRecord> records = [];

		foreach (string folder in System.IO.Directory.EnumerateDirectories(this.jobsFolder))
		{
			string id = Path.GetFileName(folder);

			if (id.EndsWith(OutboxStore.PartialSuffix, StringComparison.Ordinal))
			{
				continue;
			}

			string jobFile = Path.Combine(folder, OutboxStore.JobFileName);

			try
			{
				OutboxJobRecord record = OutboxJobFile.Read(File.ReadAllBytes(jobFile), jobFile);

				// A file copied into another job's folder would be sent, and cleared up, as that job
				if (record.Id != id)
				{
					throw new FormatException(ExceptionMessages.FormatJobFileUnreadable(jobFile, $"it is job {record.Id}, in the folder of job {id}."));
				}

				records.Add(record);
			}
			catch (Exception exception) when (exception is FormatException or IOException or UnauthorizedAccessException)
			{
				if (logUnreadable)
				{
					OutboxLog.JobUnreadable(this.logger, id, folder, exception);
				}
			}
		}

		return records.OrderBy(record => record.Sequence).ThenBy(record => record.Id, StringComparer.Ordinal).ToList();
	}

	/// <summary>
	/// Gets a job's folder.
	/// </summary>
	/// <param name="record">The job.</param>
	/// <returns>Its folder.</returns>
	private string GetJobFolder(OutboxJobRecord record)
	{
		return Path.Combine(this.jobsFolder, record.Id);
	}

	/// <summary>
	/// Deletes a file or a folder and all it holds, logging a failure rather than throwing it, as each is tried again
	/// later.
	/// </summary>
	/// <param name="path">The file or folder.</param>
	/// <returns>Whether it is gone.</returns>
	private bool TryDelete(string path)
	{
		try
		{
			if (System.IO.Directory.Exists(path))
			{
				System.IO.Directory.Delete(path, recursive: true);
			}
			else
			{
				File.Delete(path);
			}

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			OutboxLog.DeleteFailed(this.logger, path, exception);

			return false;
		}
	}

	/// <summary>
	/// Throws if the store has been disposed.
	/// </summary>
	/// <exception cref="ObjectDisposedException">It has.</exception>
	private void ThrowIfDisposed()
	{
		ObjectDisposedException.ThrowIf(this.isDisposed != 0, this);
	}
}
