using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Latiprimere.CloudPrinting.Server.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace Latiprimere.CloudPrinting.Server.Queue;

/// <summary>
/// Offices' printers and jobs, over the store: encrypts what goes in, and makes each change on top of the last one.
/// </summary>
internal sealed class CloudPrintQueue
{
	private const int MaxAttempts = 50;                                    // How often a change is tried again after another's
	private static readonly TimeSpan DocumentGrace = TimeSpan.FromHours(1); // How long a finished job's document is looked for

	private readonly ICloudPrintStore store;                               // Where everything is kept
	private readonly RecordProtector protector;                            // Encrypts it
	private readonly ILogger logger;                                       // Where to log
	private readonly ConcurrentDictionary<(string OfficeId, string PrinterName), DateTimeOffset> seen; // When each was heard from, by this server
	private readonly ConditionalWeakTable<StoredCloudPrinter, CloudPrinter> read; // Printers decrypted, for as long as the store has them so
	private readonly ConcurrentDictionary<string, bool> unreadable;        // What has been logged as unreadable

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintQueue"/> class.
	/// </summary>
	/// <param name="store">Where everything is kept.</param>
	/// <param name="provider">The keys it is encrypted with.</param>
	/// <param name="options">The settings.</param>
	/// <param name="timeProvider">The clock.</param>
	/// <param name="logger">Where to log.</param>
	internal CloudPrintQueue(ICloudPrintStore store, IDataProtectionProvider provider, CloudPrintServerOptions options, TimeProvider timeProvider, ILogger logger)
	{
		this.store = store;
		this.protector = new RecordProtector(provider);
		this.Options = options;
		this.TimeProvider = timeProvider;
		this.logger = logger;
		this.seen = new ConcurrentDictionary<(string OfficeId, string PrinterName), DateTimeOffset>();
		this.read = new ConditionalWeakTable<StoredCloudPrinter, CloudPrinter>();
		this.unreadable = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);
	}

	/// <summary>
	/// Gets the settings.
	/// </summary>
	internal CloudPrintServerOptions Options { get; }

	/// <summary>
	/// Gets the clock.
	/// </summary>
	internal TimeProvider TimeProvider { get; }

	/// <summary>
	/// Gets the time.
	/// </summary>
	internal DateTimeOffset Now
	{
		get
		{
			return this.TimeProvider.GetUtcNow();
		}
	}

	/// <summary>
	/// Reads every printer that can be read.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The printers.</returns>
	internal async Task<IReadOnlyList<CloudPrinter>> GetPrintersAsync(CancellationToken cancellationToken)
	{
		List<CloudPrinter> printers = [];

		foreach (StoredCloudPrinter stored in await this.store.GetPrintersAsync(cancellationToken).ConfigureAwait(false))
		{
			if (await this.ReadAsync(stored).ConfigureAwait(false) is { } printer)
			{
				printers.Add(printer);
			}
		}

		return printers;
	}

	/// <summary>
	/// Counts an office's printers.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>How many are stored.</returns>
	internal async Task<int> CountPrintersAsync(string officeId, CancellationToken cancellationToken)
	{
		return (await this.store.GetPrintersAsync(cancellationToken).ConfigureAwait(false)).Count(printer => printer.OfficeId == officeId);
	}

	/// <summary>
	/// Reads a printer.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The printer, or <see langword="null"/> if there is none that can be read.</returns>
	internal async Task<CloudPrinter?> FindPrinterAsync(string officeId, string printerName, CancellationToken cancellationToken)
	{
		StoredCloudPrinter? stored = await this.store.FindPrinterAsync(officeId, printerName, cancellationToken).ConfigureAwait(false);

		return stored is null ? null : await this.ReadAsync(stored).ConfigureAwait(false);
	}

	/// <summary>
	/// Checks whether a printer's office has been heard from lately.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <returns>Whether it has.</returns>
	internal bool IsConnected(CloudPrinter printer)
	{
		DateTimeOffset here = this.seen.GetValueOrDefault((printer.OfficeId, printer.Name));
		DateTimeOffset last = here > printer.LastSeenAt ? here : printer.LastSeenAt;

		return printer.IsShared && this.Now - last < this.Options.OfflineAfter;
	}

	/// <summary>
	/// Changes a printer, or adds it.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="change">Gives the printer as it becomes, from what it is, or <see langword="null"/> to leave it. It
	/// can be called more than once.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The printer, or <see langword="null"/> if it was left as it was.</returns>
	internal async Task<CloudPrinter?> ChangePrinterAsync(string officeId, string printerName, Func<CloudPrinter?, CloudPrinter?> change, CancellationToken cancellationToken)
	{
		for (int attempt = 0; attempt < CloudPrintQueue.MaxAttempts; attempt++)
		{
			StoredCloudPrinter? stored = await this.store.FindPrinterAsync(officeId, printerName, cancellationToken).ConfigureAwait(false);
			CloudPrinter? current = stored is null ? null : await this.ReadAsync(stored).ConfigureAwait(false);
			CloudPrinter? changed = change(current);

			if (changed is null)
			{
				return null;
			}

			// One that can't be read any more is replaced, which its version allows
			changed = changed with { Version = stored?.Version ?? 0 };

			if (await this.store.SavePrinterAsync(await this.protector.ProtectAsync(changed).ConfigureAwait(false), cancellationToken).ConfigureAwait(false))
			{
				return changed;
			}
		}

		throw new IOException("The printer couldn't be saved, as it kept changing.");
	}

	/// <summary>
	/// Records that a printer's office was heard from. It is stored now and then, for other servers and for after a
	/// restart.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>A task that completes once it is recorded.</returns>
	internal async Task SeeAsync(CloudPrinter printer, CancellationToken cancellationToken)
	{
		DateTimeOffset now = this.Now;
		this.seen[(printer.OfficeId, printer.Name)] = now;

		if (now - printer.LastSeenAt >= this.Options.OfflineAfter / 4)
		{
			await this
				.ChangePrinterAsync(printer.OfficeId, printer.Name, current => current is { IsShared: true } ? current with { LastSeenAt = now } : null, cancellationToken)
				.ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Deletes a printer, its jobs and their documents.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>Whether there was one.</returns>
	internal async Task<bool> RemovePrinterAsync(string officeId, string printerName, CancellationToken cancellationToken)
	{
		bool isStored = await this.store.FindPrinterAsync(officeId, printerName, cancellationToken).ConfigureAwait(false) is not null;
		await this.store.DeletePrinterAsync(officeId, printerName, cancellationToken).ConfigureAwait(false);
		this.seen.TryRemove((officeId, printerName), out _);

		return isStored;
	}

	/// <summary>
	/// Deletes an office's printers, their jobs and their documents.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>How many printers there were.</returns>
	internal async Task<int> RemoveOfficeAsync(string officeId, CancellationToken cancellationToken)
	{
		int removed = 0;

		foreach (StoredCloudPrinter printer in await this.store.GetPrintersAsync(cancellationToken).ConfigureAwait(false))
		{
			if (printer.OfficeId == officeId && await this.RemovePrinterAsync(officeId, printer.PrinterName, cancellationToken).ConfigureAwait(false))
			{
				removed++;
			}
		}

		return removed;
	}

	/// <summary>
	/// Counts an office's unfinished jobs.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer whose jobs to count, or <see langword="null"/> for all of them.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>How many there are.</returns>
	internal async Task<int> CountUnfinishedJobsAsync(string officeId, string? printerName, CancellationToken cancellationToken)
	{
		if (printerName is not null)
		{
			return (await this.store.GetJobsAsync(officeId, printerName, includeFinished: false, cancellationToken).ConfigureAwait(false)).Count;
		}

		int count = 0;

		foreach (StoredCloudPrinter printer in await this.store.GetPrintersAsync(cancellationToken).ConfigureAwait(false))
		{
			if (printer.OfficeId == officeId)
			{
				count += (await this.store.GetJobsAsync(officeId, printer.PrinterName, includeFinished: false, cancellationToken).ConfigureAwait(false)).Count;
			}
		}

		return count;
	}

	/// <summary>
	/// Counts a client's unfinished jobs at an office.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="clientId">The client.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>How many it has.</returns>
	internal async Task<int> CountClientJobsAsync(string officeId, string clientId, CancellationToken cancellationToken)
	{
		int count = 0;

		foreach (StoredCloudPrinter printer in await this.store.GetPrintersAsync(cancellationToken).ConfigureAwait(false))
		{
			if (printer.OfficeId == officeId)
			{
				count += (await this.GetJobsAsync(officeId, printer.PrinterName, includeFinished: false, cancellationToken).ConfigureAwait(false)).Count(job => job.ClientId == clientId);
			}
		}

		return count;
	}

	/// <summary>
	/// Adds a job, once its document is stored.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="document">The document, read to its end.</param>
	/// <param name="createJob">Creates the job from its stored form, whose key it keeps, its document's key and its
	/// document's size.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The job, waiting, or <see langword="null"/> if its printer was removed in the meantime.</returns>
	/// <exception cref="DocumentTooLargeException">The document is larger than the application takes.</exception>
	internal async Task<CloudJob?> AddJobAsync
	(
		string                                       officeId,
		string                                       printerName,
		Stream                                       document,
		Func<StoredCloudJob, byte[], long, CloudJob> createJob,
		CancellationToken                            cancellationToken
	)
	{
		byte[] documentKey = RandomNumberGenerator.GetBytes(DocumentCipher.KeyBytes);
		DateTimeOffset now = this.Now;
		StoredCloudJob stored = new StoredCloudJob
		{
			OfficeId    = officeId,
			PrinterName = printerName,
			Key         = Guid.NewGuid().ToString("N"),
			IsFinished  = false,
			ChangedAt   = now,
			Data        = ReadOnlyMemory<byte>.Empty
		};

		using EncryptingStream encrypted = new EncryptingStream(document, documentKey, this.Options.MaxDocumentBytes);
		await this.store.AddDocumentAsync(officeId, printerName, stored.Key, encrypted, cancellationToken).ConfigureAwait(false);

		try
		{
			CloudJob job = createJob(stored, documentKey, encrypted.DocumentBytes);

			if (await this.store.AddJobAsync(this.protector.Protect(job, now), cancellationToken).ConfigureAwait(false) is { } added)
			{
				return job with { Stored = added };
			}
		}
		catch
		{
			await this.DeleteDocumentAsync(stored).ConfigureAwait(false);

			throw;
		}

		await this.DeleteDocumentAsync(stored).ConfigureAwait(false);

		return null;
	}

	/// <summary>
	/// Reads a job.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="jobId">The job's number.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The job, or <see langword="null"/> if that printer has none that can be read.</returns>
	internal async Task<CloudJob?> FindJobAsync(string officeId, string printerName, int jobId, CancellationToken cancellationToken)
	{
		StoredCloudJob? stored = await this.store.FindJobAsync(officeId, printerName, jobId, cancellationToken).ConfigureAwait(false);

		return stored is null ? null : this.Read(stored);
	}

	/// <summary>
	/// Reads a printer's jobs, oldest first.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="includeFinished">Whether to read finished ones too.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <param name="changedFrom">The lowest version to read, for the jobs that changed since one was read.</param>
	/// <returns>The jobs that can be read.</returns>
	internal async Task<IReadOnlyList<CloudJob>> GetJobsAsync(string officeId, string printerName, bool includeFinished, CancellationToken cancellationToken, int changedFrom = 0)
	{
		return (await this.store.GetJobsAsync(officeId, printerName, includeFinished, cancellationToken).ConfigureAwait(false))
			.Where(stored => stored.Version >= changedFrom)
			.Select(this.Read)
			.OfType<CloudJob>()
			.ToList();
	}

	/// <summary>
	/// Changes a job, on top of whatever changed it last, and deletes its document if that finishes it.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="jobId">The job's number.</param>
	/// <param name="change">Gives the job as it becomes, or <see langword="null"/> if it can't. It can be called more
	/// than once.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The job as it became, or <see langword="null"/> if it can't or isn't there.</returns>
	internal async Task<CloudJob?> ChangeJobAsync(string officeId, string printerName, int jobId, Func<CloudJob, CloudJob?> change, CancellationToken cancellationToken)
	{
		for (int attempt = 0; attempt < CloudPrintQueue.MaxAttempts; attempt++)
		{
			CloudJob? current = await this.FindJobAsync(officeId, printerName, jobId, cancellationToken).ConfigureAwait(false);
			CloudJob? changed = current is null ? null : change(current);

			if (changed is null || changed == current)
			{
				return changed;
			}

			if (await this.store.SaveJobAsync(this.protector.Protect(changed, this.Now), cancellationToken).ConfigureAwait(false) is not { } stored)
			{
				continue;
			}

			CloudPrintLog.JobChanged(this.logger, officeId, printerName, jobId, changed.State);

			if (changed.IsFinished)
			{
				await this.DeleteDocumentAsync(stored).ConfigureAwait(false);
			}

			return changed with { Stored = stored };
		}

		throw new IOException("The job couldn't be saved, as it kept changing.");
	}

	/// <summary>
	/// Opens a job's document.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The document, decrypted as it is read, or <see langword="null"/> if it is gone.</returns>
	internal async Task<Stream?> OpenDocumentAsync(CloudJob job, CancellationToken cancellationToken)
	{
		StoredCloudJob stored = job.Stored;
		Stream? encrypted = await this.store.OpenDocumentAsync(stored.OfficeId, stored.PrinterName, stored.Key, cancellationToken).ConfigureAwait(false);

		return encrypted is null ? null : new DecryptingStream(encrypted, job.DocumentKey);
	}

	/// <summary>
	/// Waits for one of a printer's jobs to change.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="after">The latest version known.</param>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The latest version.</returns>
	internal Task<int> WaitForChangeAsync(string officeId, string printerName, int after, CancellationToken cancellationToken)
	{
		return this.store.WaitForChangeAsync(officeId, printerName, after, cancellationToken);
	}

	/// <summary>
	/// Ends jobs that have waited too long, and deletes finished ones that have been kept long enough.
	/// </summary>
	/// <param name="isFirst">Whether to look for every finished job's document, as one can be left by a crash.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is done.</returns>
	internal async Task CleanUpAsync(bool isFirst, CancellationToken cancellationToken)
	{
		foreach (StoredCloudPrinter storedPrinter in await this.store.GetPrintersAsync(cancellationToken).ConfigureAwait(false))
		{
			CloudPrinter? printer = await this.ReadAsync(storedPrinter).ConfigureAwait(false);
			bool isConnected = printer is not null && this.IsConnected(printer);

			IReadOnlyList<StoredCloudJob> jobs = await this.store.GetJobsAsync(storedPrinter.OfficeId, storedPrinter.PrinterName, includeFinished: true, cancellationToken).ConfigureAwait(false);

			// Without a limit, whoever prints and cancels again and again would fill the server's memory
			HashSet<int> tooMany = jobs
				.Where(job => job.IsFinished)
				.OrderByDescending(job => job.ChangedAt)
				.ThenByDescending(job => job.JobId)
				.Skip(this.Options.MaxFinishedJobsPerPrinter)
				.Select(job => job.JobId)
				.ToHashSet();

			foreach (StoredCloudJob stored in jobs)
			{
				await this.CleanUpAsync(stored, tooMany.Contains(stored.JobId), isConnected, isFirst, cancellationToken).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// Ends, or deletes, one job if it is time to.
	/// </summary>
	/// <param name="stored">The job.</param>
	/// <param name="isOneTooMany">Whether its printer has enough finished jobs without it.</param>
	/// <param name="isConnected">Whether its office has been heard from lately.</param>
	/// <param name="isFirst">Whether to look for its document however long ago it finished.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is done.</returns>
	private async Task CleanUpAsync(StoredCloudJob stored, bool isOneTooMany, bool isConnected, bool isFirst, CancellationToken cancellationToken)
	{
		TimeSpan unchangedFor = this.Now - stored.ChangedAt;

		if (stored.IsFinished)
		{
			if (isOneTooMany || unchangedFor >= this.Options.KeepFinishedFor)
			{
				await this.store.DeleteJobAsync(stored.OfficeId, stored.PrinterName, stored.JobId, cancellationToken).ConfigureAwait(false);
			}
			else if (isFirst || unchangedFor < CloudPrintQueue.DocumentGrace)
			{
				await this.DeleteDocumentAsync(stored).ConfigureAwait(false);
			}

			return;
		}

		if (unchangedFor < this.Options.ExpireAfter)
		{
			return;
		}

		if (this.Read(stored) is null)
		{
			// Its document can't be decrypted either, so nobody can print it. It was logged as unreadable
			if (unchangedFor >= this.Options.ExpireAfter + this.Options.KeepFinishedFor)
			{
				await this.store.DeleteJobAsync(stored.OfficeId, stored.PrinterName, stored.JobId, cancellationToken).ConfigureAwait(false);
			}

			return;
		}

		// A job the office has is left alone while the office is there: it can wait at a printer that is off
		await this
			.ChangeJobAsync
			(
				stored.OfficeId,
				stored.PrinterName,
				stored.JobId,
				job => job.Stored.Version != stored.Version || (job.DeviceId is not null && isConnected) ? null : JobRules.Expire(job, this.Options.ExpireAfter, this.Now),
				cancellationToken
			)
			.ConfigureAwait(false);
	}

	/// <summary>
	/// Deletes a finished job's document. A failure is logged, and tried again when jobs are next cleaned up.
	/// </summary>
	/// <param name="stored">The job.</param>
	/// <returns>A task that completes once it is gone, or couldn't be deleted.</returns>
	private async Task DeleteDocumentAsync(StoredCloudJob stored)
	{
		try
		{
			// Not cancelled with the request that finished the job, as nothing else would delete it soon
			await this.store.DeleteDocumentAsync(stored.OfficeId, stored.PrinterName, stored.Key, CancellationToken.None).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			CloudPrintLog.DeleteFailed(this.logger, $"{stored.OfficeId}/{stored.PrinterName}/{stored.Key}", exception);
		}
	}

	/// <summary>
	/// Decrypts a printer, logging one that can't be.
	/// </summary>
	/// <param name="stored">The stored printer.</param>
	/// <returns>The printer, or <see langword="null"/>.</returns>
	private async Task<CloudPrinter?> ReadAsync(StoredCloudPrinter stored)
	{
		// Every request asks for its printer, and one with much to say of itself takes a tenth of a second to read
		if (this.read.TryGetValue(stored, out CloudPrinter? known))
		{
			return known;
		}

		try
		{
			CloudPrinter printer = await this.protector.UnprotectAsync(stored).ConfigureAwait(false);
			this.read.AddOrUpdate(stored, printer);

			return printer;
		}
		catch (Exception exception) when (exception is CryptographicException or FormatException)
		{
			this.LogUnreadable($"{stored.OfficeId}/{stored.PrinterName}", exception);

			return null;
		}
	}

	/// <summary>
	/// Decrypts a job, logging one that can't be.
	/// </summary>
	/// <param name="stored">The stored job.</param>
	/// <returns>The job, or <see langword="null"/>.</returns>
	private CloudJob? Read(StoredCloudJob stored)
	{
		try
		{
			return this.protector.Unprotect(stored);
		}
		catch (Exception exception) when (exception is CryptographicException or FormatException)
		{
			this.LogUnreadable($"{stored.OfficeId}/{stored.PrinterName}/{stored.JobId}", exception);

			return null;
		}
	}

	/// <summary>
	/// Logs, once, that something can't be decrypted.
	/// </summary>
	/// <param name="name">What it is.</param>
	/// <param name="exception">Why.</param>
	private void LogUnreadable(string name, Exception exception)
	{
		if (this.unreadable.TryAdd(name, true))
		{
			CloudPrintLog.RecordUnreadable(this.logger, name, exception);
		}
	}
}
