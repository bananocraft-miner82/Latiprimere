using System.Collections.Concurrent;
using System.Globalization;
using Latiprimere.CloudPrinting.Server.Resources;
using Microsoft.Extensions.Logging;

namespace Latiprimere.CloudPrinting.Server.Storage;

/// <summary>
/// Keeps offices' printers, jobs and documents in files, for an application on one server, written so a crash leaves
/// either the whole of a change or none of it, and held by a lock file so one application at a time uses them.
/// </summary>
/// <remarks>
/// <code>
/// cloud-printing.lock
/// office-&lt;office&gt;/printer-&lt;printer&gt;/printer.json
/// office-&lt;office&gt;/printer-&lt;printer&gt;/&lt;key&gt;.document
/// office-&lt;office&gt;/printer-&lt;printer&gt;/&lt;key&gt;.job
/// office-&lt;office&gt;/printer-&lt;printer&gt;/last-number      so a deleted job's number isn't given again
/// office-&lt;office&gt;/printer-&lt;printer&gt;/*.tmp            a file being written: removed when the store opens
/// </code>
/// The printers and jobs are held in memory too, so files are only read when the store opens. Documents aren't.
/// </remarks>
internal sealed class CloudPrintFileStore : ICloudPrintStore, IDisposable
{
	/// <summary>
	/// The lock file's name.
	/// </summary>
	internal const string LockFileName = "cloud-printing.lock";

	/// <summary>
	/// The ending of a job's file.
	/// </summary>
	internal const string JobSuffix = ".job";

	/// <summary>
	/// The ending of a document's file.
	/// </summary>
	internal const string DocumentSuffix = ".document";

	private const string OfficePrefix = "office-";              // Before each name, so none is one Windows reserves
	private const string PrinterPrefix = "printer-";
	private const string PrinterFileName = "printer.json";
	private const string LastNumberFileName = "last-number";
	private const string TemporarySuffix = ".tmp";

	private readonly string directory;                          // The store's folder
	private readonly FileStream lockFile;                       // Held open, shared with no one, while in use
	private readonly ILogger logger;                            // Where to log
	private readonly ConcurrentDictionary<(string OfficeId, string PrinterName), PrinterFolder> folders; // Every printer
	private int isDisposed;                                     // 1 once disposed

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintFileStore"/> class.
	/// </summary>
	/// <param name="directory">The store's folder.</param>
	/// <param name="lockFile">Its lock, held.</param>
	/// <param name="logger">Where to log.</param>
	private CloudPrintFileStore(string directory, FileStream lockFile, ILogger logger)
	{
		this.directory = directory;
		this.lockFile = lockFile;
		this.logger = logger;
		this.folders = new ConcurrentDictionary<(string OfficeId, string PrinterName), PrinterFolder>();
	}

	/// <summary>
	/// Opens the store's folder, creating it, for the current user only, if it doesn't exist, and reads what is in it.
	/// What a crash left half-written is removed. A printer or job that can't be read is logged and left where it is.
	/// </summary>
	/// <param name="directory">The folder.</param>
	/// <param name="logger">Where to log.</param>
	/// <returns>The store, holding the folder's lock until disposed.</returns>
	/// <exception cref="IOException">Another application has the folder.</exception>
	internal static CloudPrintFileStore Open(string directory, ILogger logger)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(directory);
		ArgumentNullException.ThrowIfNull(logger);

		string folder = Path.GetFullPath(directory);
		PrivateFiles.CreateFolder(folder);

		FileStream lockFile;

		try
		{
			lockFile = new FileStream(Path.Combine(folder, CloudPrintFileStore.LockFileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
		}
		catch (IOException exception)
		{
			throw new IOException(ExceptionMessages.FormatStoreInUse(folder), exception);
		}

		CloudPrintFileStore store = new CloudPrintFileStore(folder, lockFile, logger);

		try
		{
			store.Load();
		}
		catch
		{
			store.Dispose();

			throw;
		}

		return store;
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<StoredCloudPrinter>> GetPrintersAsync(CancellationToken cancellationToken)
	{
		this.ThrowIfDisposed();

		IReadOnlyList<StoredCloudPrinter> printers = this.folders.Values
			.Select(folder => folder.Printer)
			.OfType<StoredCloudPrinter>()
			.OrderBy(printer => printer.OfficeId, StringComparer.Ordinal)
			.ThenBy(printer => printer.PrinterName, StringComparer.Ordinal)
			.ToList();

		return Task.FromResult(printers);
	}

	/// <inheritdoc/>
	public Task<StoredCloudPrinter?> FindPrinterAsync(string officeId, string printerName, CancellationToken cancellationToken)
	{
		this.ThrowIfDisposed();

		return Task.FromResult(this.FindFolder(officeId, printerName)?.Printer);
	}

	/// <inheritdoc/>
	public Task<bool> SavePrinterAsync(StoredCloudPrinter printer, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(printer);

		return this.ChangeAsync
		(
			printer.OfficeId,
			printer.PrinterName,
			async folder =>
			{
				if ((folder.Printer?.Version ?? 0) != printer.Version)
				{
					return false;
				}

				// Those that couldn't be deleted with an earlier printer of this name, or they would be its jobs after a restart
				if (folder.Printer is null)
				{
					CloudPrintFileStore.DeleteForgottenJobs(folder);
				}

				StoredCloudPrinter saved = printer with { Version = printer.Version + 1 };
				await this.ReplaceFileAsync(folder, CloudPrintFileStore.PrinterFileName, StoredFiles.Write(saved), cancellationToken).ConfigureAwait(false);
				folder.Printer = saved;

				return true;
			},
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task DeletePrinterAsync(string officeId, string printerName, CancellationToken cancellationToken)
	{
		return this.ChangeAsync
		(
			officeId,
			printerName,
			async folder =>
			{
				if (!Directory.Exists(folder.Path))
				{
					return false;
				}

				// The number stays, so a job of a printer shared again under this name isn't taken for an old one
				await this.SaveLastNumberAsync(folder, cancellationToken).ConfigureAwait(false);

				// First, and nothing is lost if it fails. From here on no job is added, and none left is read after a restart
				File.Delete(Path.Combine(folder.Path, CloudPrintFileStore.PrinterFileName));
				folder.Printer = null;
				folder.RemoveJobs(_ => true);

				// Not a document on its way in, which Windows doesn't let go of: whoever writes it finds the printer gone
				foreach (string file in CloudPrintFileStore.FindFiles(folder, CloudPrintFileStore.JobSuffix).Concat(CloudPrintFileStore.FindFiles(folder, CloudPrintFileStore.DocumentSuffix)))
				{
					this.TryDelete(file);
				}

				return true;
			},
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<StoredCloudJob>> GetJobsAsync(string officeId, string printerName, bool includeFinished, CancellationToken cancellationToken)
	{
		this.ThrowIfDisposed();

		IReadOnlyList<StoredCloudJob> jobs = this.FindFolder(officeId, printerName) is { } folder
			? folder.Jobs.Values.Where(job => includeFinished || !job.IsFinished).OrderBy(job => job.JobId).ToList()
			: [];

		return Task.FromResult(jobs);
	}

	/// <inheritdoc/>
	public Task<StoredCloudJob?> FindJobAsync(string officeId, string printerName, int jobId, CancellationToken cancellationToken)
	{
		this.ThrowIfDisposed();

		return Task.FromResult(this.FindFolder(officeId, printerName)?.Jobs.GetValueOrDefault(jobId));
	}

	/// <inheritdoc/>
	public async Task AddDocumentAsync(string officeId, string printerName, string key, Stream document, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(document);
		this.ThrowIfDisposed();

		// Outside the gate, as it can take minutes. Nothing else writes a file of this name
		PrinterFolder folder = this.GetFolder(officeId, printerName);
		string path = CloudPrintFileStore.GetDocumentPath(folder, key);
		string temporary = path + CloudPrintFileStore.TemporarySuffix;
		Directory.CreateDirectory(folder.Path);

		try
		{
			FileStream file = PrivateFiles.CreateFile(temporary);

			await using (file.ConfigureAwait(false))
			{
				await document.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
				file.Flush(flushToDisk: true);
			}

			File.Move(temporary, path);
		}
		catch
		{
			this.TryDelete(temporary);

			throw;
		}
	}

	/// <inheritdoc/>
	public Task<Stream?> OpenDocumentAsync(string officeId, string printerName, string key, CancellationToken cancellationToken)
	{
		this.ThrowIfDisposed();

		if (this.FindFolder(officeId, printerName) is not { } folder)
		{
			return Task.FromResult<Stream?>(null);
		}

		try
		{
			// Can be deleted while it is read, as a job can be cancelled while its document is on its way
			return Task.FromResult<Stream?>
			(
				new FileStream
				(
					CloudPrintFileStore.GetDocumentPath(folder, key),
					FileMode.Open,
					FileAccess.Read,
					FileShare.Read | FileShare.Delete,
					bufferSize: 81920,
					useAsync: true
				)
			);
		}
		catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
		{
			return Task.FromResult<Stream?>(null);
		}
	}

	/// <inheritdoc/>
	public Task DeleteDocumentAsync(string officeId, string printerName, string key, CancellationToken cancellationToken)
	{
		this.ThrowIfDisposed();

		if (this.FindFolder(officeId, printerName) is { } folder && Directory.Exists(folder.Path))
		{
			File.Delete(CloudPrintFileStore.GetDocumentPath(folder, key));
		}

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task<StoredCloudJob?> AddJobAsync(StoredCloudJob job, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(job);

		return this.ChangeAsync<StoredCloudJob?>
		(
			job.OfficeId,
			job.PrinterName,
			async folder =>
			{
				if (folder.Printer is null)
				{
					return null;
				}

				int number = folder.LastNumber + 1;

				return await this.WriteJobAsync(folder, job with { JobId = number, Version = number }, cancellationToken).ConfigureAwait(false);
			},
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<StoredCloudJob?> SaveJobAsync(StoredCloudJob job, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(job);

		return this.ChangeAsync<StoredCloudJob?>
		(
			job.OfficeId,
			job.PrinterName,
			async folder => folder.Jobs.GetValueOrDefault(job.JobId)?.Version != job.Version
				? null
				: await this.WriteJobAsync(folder, job with { Version = folder.LastNumber + 1 }, cancellationToken).ConfigureAwait(false),
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task DeleteJobAsync(string officeId, string printerName, int jobId, CancellationToken cancellationToken)
	{
		return this.ChangeAsync
		(
			officeId,
			printerName,
			async folder =>
			{
				if (!folder.Jobs.TryGetValue(jobId, out StoredCloudJob? job))
				{
					return false;
				}

				// The job before its document: a document with no job is removed when the store opens
				await this.SaveLastNumberAsync(folder, cancellationToken).ConfigureAwait(false);
				File.Delete(Path.Combine(folder.Path, job.Key + CloudPrintFileStore.JobSuffix));
				folder.RemoveJobs(other => other.JobId == jobId);
				File.Delete(CloudPrintFileStore.GetDocumentPath(folder, job.Key));

				return true;
			},
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<int> WaitForChangeAsync(string officeId, string printerName, int after, CancellationToken cancellationToken)
	{
		this.ThrowIfDisposed();

		return this.GetFolder(officeId, printerName).WaitAsync(after, cancellationToken);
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
	/// Finds a printer's files of one kind.
	/// </summary>
	/// <param name="folder">The printer's folder.</param>
	/// <param name="suffix">The end of their names.</param>
	/// <returns>Their paths, listed before any of them is deleted.</returns>
	private static string[] FindFiles(PrinterFolder folder, string suffix)
	{
		return Directory.Exists(folder.Path) ? Directory.GetFiles(folder.Path, "*" + suffix) : [];
	}

	/// <summary>
	/// Deletes the files of jobs that the store doesn't have.
	/// </summary>
	/// <param name="folder">The printer's folder.</param>
	/// <exception cref="IOException">One couldn't be deleted.</exception>
	private static void DeleteForgottenJobs(PrinterFolder folder)
	{
		HashSet<string> known = folder.Jobs.Values.Select(job => job.Key).ToHashSet(StringComparer.Ordinal);

		foreach (string file in CloudPrintFileStore.FindFiles(folder, CloudPrintFileStore.JobSuffix).Where(file => !known.Contains(Path.GetFileNameWithoutExtension(file))))
		{
			File.Delete(file);
		}
	}

	/// <summary>
	/// Gets the path of a document's file.
	/// </summary>
	/// <param name="folder">The printer's folder.</param>
	/// <param name="key">The job's key.</param>
	/// <returns>The path.</returns>
	private static string GetDocumentPath(PrinterFolder folder, string key)
	{
		return Path.Combine(folder.Path, key + CloudPrintFileStore.DocumentSuffix);
	}

	/// <summary>
	/// Makes one change to a printer's folder, with no other at the same time.
	/// </summary>
	/// <typeparam name="T">What the change gives.</typeparam>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer.</param>
	/// <param name="change">The change.</param>
	/// <param name="cancellationToken">A token to stop waiting for the changes before it.</param>
	/// <returns>What it gave.</returns>
	private async Task<T> ChangeAsync<T>(string officeId, string printerName, Func<PrinterFolder, Task<T>> change, CancellationToken cancellationToken)
	{
		this.ThrowIfDisposed();

		PrinterFolder folder = this.GetFolder(officeId, printerName);
		await folder.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			return await change(folder).ConfigureAwait(false);
		}
		finally
		{
			folder.Gate.Release();
		}
	}

	/// <summary>
	/// Writes a job's file, and tells whoever waits. The caller holds the folder's gate.
	/// </summary>
	/// <param name="folder">The printer's folder.</param>
	/// <param name="job">The job, with its new version.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job.</returns>
	private async Task<StoredCloudJob> WriteJobAsync(PrinterFolder folder, StoredCloudJob job, CancellationToken cancellationToken)
	{
		await this.ReplaceFileAsync(folder, job.Key + CloudPrintFileStore.JobSuffix, StoredFiles.Write(job), cancellationToken).ConfigureAwait(false);
		folder.SetJob(job);
		folder.Announce(job.Version);

		return job;
	}

	/// <summary>
	/// Writes the latest number given, before the job that shows it is deleted.
	/// </summary>
	/// <param name="folder">The printer's folder.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is on disk.</returns>
	private Task SaveLastNumberAsync(PrinterFolder folder, CancellationToken cancellationToken)
	{
		byte[] number = System.Text.Encoding.ASCII.GetBytes(folder.LastNumber.ToString(CultureInfo.InvariantCulture));

		return this.ReplaceFileAsync(folder, CloudPrintFileStore.LastNumberFileName, number, cancellationToken);
	}

	/// <summary>
	/// Writes a file under another name, then gives it its own, so a crash leaves the old one or the new.
	/// </summary>
	/// <param name="folder">The printer's folder.</param>
	/// <param name="fileName">The file's name.</param>
	/// <param name="bytes">What it holds.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is on disk.</returns>
	private async Task ReplaceFileAsync(PrinterFolder folder, string fileName, byte[] bytes, CancellationToken cancellationToken)
	{
		string path = Path.Combine(folder.Path, fileName);
		string temporary = $"{path}.{Guid.NewGuid():N}{CloudPrintFileStore.TemporarySuffix}";
		Directory.CreateDirectory(folder.Path);

		try
		{
			await PrivateFiles.WriteAsync(temporary, bytes, cancellationToken).ConfigureAwait(false);
			File.Move(temporary, path, overwrite: true);
		}
		catch
		{
			this.TryDelete(temporary);

			throw;
		}
	}

	/// <summary>
	/// Finds a printer that has been stored or waited for.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer.</param>
	/// <returns>Its folder, or <see langword="null"/>.</returns>
	private PrinterFolder? FindFolder(string officeId, string printerName)
	{
		return this.folders.GetValueOrDefault((officeId, printerName));
	}

	/// <summary>
	/// Gets a printer's folder, which isn't created on disk until something is stored in it.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer.</param>
	/// <returns>Its folder.</returns>
	private PrinterFolder GetFolder(string officeId, string printerName)
	{
		// The names come from requests. They were checked before they got here; this is the last place a path is made
		CloudNames.ThrowIfInvalid(officeId, nameof(officeId));
		CloudNames.ThrowIfInvalid(printerName, nameof(printerName));

		return this.folders.GetOrAdd
		(
			(officeId, printerName),
			key => new PrinterFolder(Path.Combine(this.directory, CloudPrintFileStore.OfficePrefix + key.OfficeId, CloudPrintFileStore.PrinterPrefix + key.PrinterName))
		);
	}

	/// <summary>
	/// Reads every printer's folder.
	/// </summary>
	private void Load()
	{
		foreach (string officeFolder in Directory.EnumerateDirectories(this.directory, CloudPrintFileStore.OfficePrefix + "*"))
		{
			foreach (string printerFolder in Directory.EnumerateDirectories(officeFolder, CloudPrintFileStore.PrinterPrefix + "*"))
			{
				string officeId = Path.GetFileName(officeFolder)[CloudPrintFileStore.OfficePrefix.Length..];
				string printerName = Path.GetFileName(printerFolder)[CloudPrintFileStore.PrinterPrefix.Length..];

				if (CloudNames.IsValid(officeId) && CloudNames.IsValid(printerName))
				{
					this.LoadPrinter(this.GetFolder(officeId, printerName), officeId, printerName);
				}
			}
		}
	}

	/// <summary>
	/// Reads one printer's folder, removing what a crash left half-written and documents whose job was never added.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer.</param>
	private void LoadPrinter(PrinterFolder folder, string officeId, string printerName)
	{
		foreach (string temporary in Directory.EnumerateFiles(folder.Path, "*" + CloudPrintFileStore.TemporarySuffix).ToList())
		{
			this.TryDelete(temporary);
		}

		string printerFile = Path.Combine(folder.Path, CloudPrintFileStore.PrinterFileName);

		if (File.Exists(printerFile))
		{
			this.TryRead(printerFile, bytes => folder.Printer = StoredFiles.ReadPrinter(bytes, printerFile, officeId, printerName));
		}
		else
		{
			// The printer was removed, and its jobs couldn't be or the application stopped before they were
			foreach (string forgotten in CloudPrintFileStore.FindFiles(folder, CloudPrintFileStore.JobSuffix))
			{
				this.TryDelete(forgotten);
			}
		}

		foreach (string jobFile in File.Exists(printerFile) ? CloudPrintFileStore.FindFiles(folder, CloudPrintFileStore.JobSuffix) : [])
		{
			this.TryRead
			(
				jobFile,
				bytes =>
				{
					StoredCloudJob job = StoredFiles.ReadJob(bytes, jobFile, officeId, printerName, Path.GetFileNameWithoutExtension(jobFile));
					folder.SetJob(job);
					folder.Announce(Math.Max(job.JobId, job.Version));
				}
			);
		}

		string numberFile = Path.Combine(folder.Path, CloudPrintFileStore.LastNumberFileName);

		if (File.Exists(numberFile) && int.TryParse(File.ReadAllText(numberFile), NumberStyles.None, CultureInfo.InvariantCulture, out int number))
		{
			folder.Announce(number);
		}

		foreach (string document in Directory.EnumerateFiles(folder.Path, "*" + CloudPrintFileStore.DocumentSuffix).ToList())
		{
			if (!File.Exists(Path.ChangeExtension(document, CloudPrintFileStore.JobSuffix)))
			{
				this.TryDelete(document);
			}
		}
	}

	/// <summary>
	/// Reads a file, logging one that can't be read, which is left where it is.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <param name="read">Reads what it holds.</param>
	private void TryRead(string path, Action<byte[]> read)
	{
		try
		{
			read(File.ReadAllBytes(path));
		}
		catch (Exception exception) when (exception is FormatException or IOException or UnauthorizedAccessException)
		{
			CloudPrintLog.StoredFileUnreadable(this.logger, path, exception);
		}
	}

	/// <summary>
	/// Deletes a file, logging a failure rather than throwing it.
	/// </summary>
	/// <param name="path">The file.</param>
	private void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			CloudPrintLog.DeleteFailed(this.logger, path, exception);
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
