using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Spooler;

namespace Latiprimere.Windows.Tests.Fakes;

/// <summary>
/// An in-memory spooler with configurable printers and jobs, recording what is submitted and deleted.
/// </summary>
internal sealed class FakeWinSpool : IWinSpool
{
	private readonly List<WindowsPrinterRecord> printers = new List<WindowsPrinterRecord>(); // Listed printers
	private readonly Dictionary<int, WindowsJobRecord?> jobs = new Dictionary<int, WindowsJobRecord?>(); // null = gone
	private readonly List<int> deletedJobIds = new List<int>(); // Jobs deleted through DeleteJob
	private readonly Dictionary<string, WindowsCapabilitiesRecord> capabilities =
		new Dictionary<string, WindowsCapabilitiesRecord>(StringComparer.OrdinalIgnoreCase); // By printer name

	/// <summary>Gets or sets the default printer's name, or <see langword="null"/> for none.</summary>
	public string? DefaultPrinterName { get; set; }

	/// <summary>Gets or sets the job ID returned by the next submission.</summary>
	public int NextJobId { get; set; } = 1;

	/// <summary>Gets the printer name of the last submission.</summary>
	public string? LastSubmittedPrinterName { get; private set; }

	/// <summary>Gets the document name of the last submission.</summary>
	public string? LastSubmittedDocumentName { get; private set; }

	/// <summary>Gets the bytes of the last submission.</summary>
	public byte[]? LastSubmittedBytes { get; private set; }

	/// <summary>Gets the output file of the last submission, if any.</summary>
	public string? LastSubmittedOutputFile { get; private set; }

	/// <summary>Gets how many times the full printer details were listed, which contacts connections' servers.</summary>
	public int FullEnumerationCount { get; private set; }

	/// <summary>Gets every name GetPrinter was asked to open, as OpenPrinter would be, in order.</summary>
	public List<string> OpenedPrinterNames { get; } = new List<string>();

	/// <summary>Gets the printer UUIDs WSD ports record, by port name.</summary>
	public Dictionary<string, string> WsdPrinterUuids { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	/// <summary>Gets the WSD ports whose UUID was read, in order.</summary>
	public List<string> WsdPortsRead { get; } = new List<string>();

	/// <summary>Gets the consumables each driver reports, by printer name; others report none.</summary>
	public Dictionary<string, IReadOnlyList<WindowsConsumableRecord>> Consumables { get; } = new Dictionary<string, IReadOnlyList<WindowsConsumableRecord>>(StringComparer.OrdinalIgnoreCase);

	/// <summary>Gets or sets what asking for consumables throws, or <see langword="null"/>.</summary>
	public Exception? ConsumablesFailure { get; set; }

	/// <summary>Gets how many times consumables were asked for.</summary>
	public int ConsumablesReadCount { get; private set; }

	/// <inheritdoc/>
	public IReadOnlyList<WindowsConsumableRecord> GetConsumables(string printerName)
	{
		this.ConsumablesReadCount++;

		if (this.ConsumablesFailure is not null)
		{
			throw this.ConsumablesFailure;
		}

		return this.Consumables.GetValueOrDefault(printerName) ?? [];
	}

	/// <inheritdoc/>
	public string? GetWsdPrinterUuid(string portName)
	{
		this.WsdPortsRead.Add(portName);

		return this.WsdPrinterUuids.GetValueOrDefault(portName);
	}

	/// <summary>Gets the number of copies of the last raw job, or 0 before the first.</summary>
	public int LastSubmittedCopies { get; private set; }

	/// <summary>Gets the cancellation token the last raw job was submitted with.</summary>
	public CancellationToken LastSubmittedCancellationToken { get; private set; }

	/// <summary>Gets what the last raw job was to start with: held, or a priority (ADR 0077).</summary>
	public WindowsJobStart LastSubmittedStart { get; private set; }

	/// <summary>Gets or sets what <see cref="GetJob"/> answers in place of the jobs set, given the job ID, as for an
	/// answer held back while another read is answered; or <see langword="null"/>.</summary>
	public Func<int, WindowsJobRecord?>? JobAnswer { get; set; }

	/// <summary>Gets the commands sent through <see cref="ControlJob"/>, in order.</summary>
	public List<(int JobId, WindowsJobControl Control)> JobControls { get; } = new List<(int JobId, WindowsJobControl Control)>();

	/// <summary>Gets the priorities set through <see cref="SetJobPriority"/>, in order.</summary>
	public List<(int JobId, int Priority)> JobPriorities { get; } = new List<(int JobId, int Priority)>();

	/// <summary>Gets or sets what <see cref="ControlJob"/> and <see cref="SetJobPriority"/> throw, as for another
	/// user's job, or <see langword="null"/>.</summary>
	public PrintException? JobChangeFailureToThrow { get; set; }

	/// <summary>Gets or sets what runs once <see cref="ControlJob"/> has applied a command, before it returns, as
	/// another thread acting while the caller waits for the spooler's answer; or <see langword="null"/>.</summary>
	public Action<int, WindowsJobControl>? AfterJobControl { get; set; }

	/// <summary>Gets the jobs deleted through <see cref="DeleteJob"/>.</summary>
	public IReadOnlyList<int> DeletedJobIds
	{
		get
		{
			return this.deletedJobIds;
		}
	}

	/// <summary>Adds a printer to the spooler.</summary>
	/// <param name="printer">The printer.</param>
	public void AddPrinter(WindowsPrinterRecord printer)
	{
		lock (this.printers)
		{
			this.printers.Add(printer);
		}
	}

	/// <summary>Removes a printer, as when it is deleted; safe while a watcher reads it.</summary>
	/// <param name="printerName">The printer's name.</param>
	public void RemovePrinter(string printerName)
	{
		lock (this.printers)
		{
			this.printers.RemoveAll(existing => string.Equals(existing.Name, printerName, StringComparison.OrdinalIgnoreCase));
		}
	}

	/// <summary>Replaces a printer's record, as when its status changes; safe while a watcher reads it.</summary>
	/// <param name="printer">The printer's new record, found by its name.</param>
	public void SetPrinter(WindowsPrinterRecord printer)
	{
		lock (this.printers)
		{
			int index = this.printers.FindIndex(existing => string.Equals(existing.Name, printer.Name, StringComparison.OrdinalIgnoreCase));
			this.printers[index] = printer;
		}
	}

	/// <summary>Sets what the spooler reports for a job; <see langword="null"/> means it has left the queue.</summary>
	/// <param name="jobId">The job ID.</param>
	/// <param name="job">The job record, or <see langword="null"/>.</param>
	public void SetJob(int jobId, WindowsJobRecord? job)
	{
		lock (this.jobs)
		{
			this.jobs[jobId] = job;
		}
	}

	/// <summary>Returns the printers added.</summary>
	/// <returns>The printers.</returns>
	public IReadOnlyList<WindowsPrinterRecord> EnumeratePrinters()
	{
		this.FullEnumerationCount++;

		return this.printers.ToList();
	}

	/// <summary>Returns the names of the printers added.</summary>
	/// <returns>The names.</returns>
	public IReadOnlyList<string> EnumeratePrinterNames()
	{
		return this.printers.Select(printer => printer.Name).ToList();
	}

	/// <summary>Returns the printer with the given name, ignoring case as Windows does.</summary>
	/// <param name="printerName">The printer name.</param>
	/// <returns>The printer, or <see langword="null"/>.</returns>
	public WindowsPrinterRecord? GetPrinter(string printerName)
	{
		lock (this.printers)
		{
			this.OpenedPrinterNames.Add(printerName);

			return this.printers.FirstOrDefault
			(
				printer => string.Equals(printer.Name, printerName, StringComparison.OrdinalIgnoreCase)
			);
		}
	}

	/// <summary>Returns the configured default printer name.</summary>
	/// <returns>The name, or <see langword="null"/>.</returns>
	public string? GetDefaultPrinterName()
	{
		return this.DefaultPrinterName;
	}

	/// <summary>Records the submission and returns <see cref="NextJobId"/>.</summary>
	/// <param name="printerName">The printer name.</param>
	/// <param name="documentName">The document name.</param>
	/// <param name="content">The data, read to the end.</param>
	/// <param name="copies">The number of copies.</param>
	/// <param name="outputFile">The output file, or <see langword="null"/>.</param>
	/// <param name="start">Recorded as <see cref="LastSubmittedStart"/>.</param>
	/// <param name="cancellationToken">Recorded, then checked before anything is recorded.</param>
	/// <returns>The job ID.</returns>
	/// <exception cref="PrintException">The printer does not exist.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	public int SubmitRawJob
	(
		string            printerName,
		string            documentName,
		Stream            content,
		int               copies,
		string?           outputFile,
		WindowsJobStart   start,
		CancellationToken cancellationToken
	)
	{
		this.LastSubmittedCancellationToken = cancellationToken;
		this.LastSubmittedStart = start;
		cancellationToken.ThrowIfCancellationRequested();
		this.LastSubmittedCopies = copies;

		if (this.GetPrinter(printerName) is null)
		{
			throw new PrintException("Invalid printer name.") { NativeErrorCode = 1801 };
		}

		using MemoryStream copy = new MemoryStream();
		content.CopyTo(copy);
		this.LastSubmittedPrinterName = printerName;
		this.LastSubmittedDocumentName = documentName;
		this.LastSubmittedBytes = copy.ToArray();
		this.LastSubmittedOutputFile = outputFile;

		return this.NextJobId;
	}

	/// <summary>Returns the job set with <see cref="SetJob(int, WindowsJobRecord?)"/>, or null if never set.</summary>
	/// <param name="printerName">Not used.</param>
	/// <param name="jobId">The job ID.</param>
	/// <returns>The job, or <see langword="null"/>.</returns>
	public WindowsJobRecord? GetJob(string printerName, int jobId)
	{
		if (this.JobAnswer is not null)
		{
			return this.JobAnswer(jobId);
		}

		lock (this.jobs)
		{
			return this.jobs.GetValueOrDefault(jobId);
		}
	}

	/// <summary>Gets or sets a failure <see cref="EnumerateJobs"/> throws, as when the queue has gone.</summary>
	public PrintException? JobListFailureToThrow { get; set; }

	/// <summary>Gets the most jobs the last <see cref="EnumerateJobs"/> call asked for, or zero if none.</summary>
	public int LastEnumerateJobsCount { get; private set; }

	/// <summary>Returns the jobs still listed, in queue position order, then by ID, at most <paramref name="count"/>.</summary>
	/// <param name="printerName">Not used.</param>
	/// <param name="count">The most jobs to return.</param>
	/// <returns>The jobs.</returns>
	public IReadOnlyList<WindowsJobRecord> EnumerateJobs(string printerName, int count)
	{
		lock (this.jobs)
		{
			this.LastEnumerateJobsCount = count;

			if (this.JobListFailureToThrow is not null)
			{
				throw this.JobListFailureToThrow;
			}

			return this.jobs.Values
				.OfType<WindowsJobRecord>()
				.OrderBy(job => job.Position)
				.ThenBy(job => job.JobId)
				.Take(count)
				.ToList();
		}
	}

	/// <summary>Deletes a job that is still listed; returns false for one that has left the queue.</summary>
	/// <param name="printerName">Not used.</param>
	/// <param name="jobId">The job ID.</param>
	/// <returns>Whether the job was deleted.</returns>
	public bool DeleteJob(string printerName, int jobId)
	{
		if (this.jobs.GetValueOrDefault(jobId) is null)
		{
			return false;
		}

		this.deletedJobIds.Add(jobId);
		this.jobs[jobId] = null;

		return true;
	}

	/// <summary>
	/// Records a command and applies it to a listed job's status: pause sets <c>Paused</c>, resume clears it, and
	/// restart clears what ended it. Returns false for a job that has left the queue.
	/// </summary>
	/// <param name="printerName">Not used.</param>
	/// <param name="jobId">The job ID.</param>
	/// <param name="control">The command.</param>
	/// <returns>Whether the job was still listed.</returns>
	public bool ControlJob(string printerName, int jobId, WindowsJobControl control)
	{
		bool isApplied = this.ApplyJobControl(jobId, control);

		if (isApplied)
		{
			this.AfterJobControl?.Invoke(jobId, control);
		}

		return isApplied;
	}

	/// <summary>
	/// Records a command and applies it to a listed job's status.
	/// </summary>
	/// <param name="jobId">The job ID.</param>
	/// <param name="control">The command.</param>
	/// <returns>Whether the job was still listed.</returns>
	private bool ApplyJobControl(int jobId, WindowsJobControl control)
	{
		lock (this.jobs)
		{
			this.JobControls.Add((jobId, control));

			if (this.JobChangeFailureToThrow is not null)
			{
				throw this.JobChangeFailureToThrow;
			}

			if (this.jobs.GetValueOrDefault(jobId) is not { } job)
			{
				return false;
			}

			const JobStatusFlags ended = JobStatusFlags.Printed | JobStatusFlags.Complete | JobStatusFlags.Error;

			this.jobs[jobId] = job with
			{
				Status = control switch
				{
					WindowsJobControl.Pause   => job.Status | JobStatusFlags.Paused,
					WindowsJobControl.Resume  => job.Status & ~JobStatusFlags.Paused,
					WindowsJobControl.Restart => (job.Status & ~ended) | JobStatusFlags.Restart,
					_                         => job.Status,
				}
			};

			return true;
		}
	}

	/// <summary>
	/// Records a priority and sets it on a listed job. Returns false for a job that has left the queue.
	/// </summary>
	/// <param name="printerName">Not used.</param>
	/// <param name="jobId">The job ID.</param>
	/// <param name="priority">The priority.</param>
	/// <returns>Whether the job was still listed.</returns>
	public bool SetJobPriority(string printerName, int jobId, int priority)
	{
		lock (this.jobs)
		{
			this.JobPriorities.Add((jobId, priority));

			if (this.JobChangeFailureToThrow is not null)
			{
				throw this.JobChangeFailureToThrow;
			}

			if (this.jobs.GetValueOrDefault(jobId) is not { } job)
			{
				return false;
			}

			this.jobs[jobId] = job with { Priority = priority };

			return true;
		}
	}

	/// <summary>
	/// Sets the capabilities reported for a printer.
	/// </summary>
	/// <param name="printerName">The printer name.</param>
	/// <param name="record">The capabilities.</param>
	public void SetCapabilities(string printerName, WindowsCapabilitiesRecord record)
	{
		this.capabilities[printerName] = record;
	}

	/// <summary>Returns the capabilities set for the printer, without the Print Capabilities unless asked for, as
	/// the real spooler does.</summary>
	/// <param name="printerName">The printer name.</param>
	/// <param name="includePrintSchema">Whether the Print Capabilities were asked for, which is recorded.</param>
	/// <returns>The capabilities, or <see langword="null"/> if none were set.</returns>
	public WindowsCapabilitiesRecord? GetCapabilities(string printerName, bool includePrintSchema)
	{
		this.PrintSchemaRequests += includePrintSchema ? 1 : 0;
		WindowsCapabilitiesRecord? record = this.capabilities.GetValueOrDefault(printerName);

		return includePrintSchema || record is null
			? record
			: record with { PrintCapabilities = null, DefaultPrintTicket = null, PrintSchemaFailure = null };
	}

	/// <summary>Gets or sets a value indicating whether change notifications can be opened; without them the
	/// watchers poll, as for a queue the spooler can't signal.</summary>
	public bool SignalsChanges { get; set; }

	/// <summary>Gets the change notifications opened, in order.</summary>
	public List<FakeChangeNotification> ChangeNotifications { get; } = [];

	/// <summary>Opens a notification a test signals, when <see cref="SignalsChanges"/> is set.</summary>
	/// <param name="printerName">The printer name.</param>
	/// <param name="changes">What it is for.</param>
	/// <returns>The notification, or <see langword="null"/>.</returns>
	public IWindowsChangeNotification? OpenChangeNotification(string printerName, WindowsChanges changes)
	{
		if (!this.SignalsChanges)
		{
			return null;
		}

		FakeChangeNotification notification = new FakeChangeNotification { Changes = changes };

		lock (this.ChangeNotifications)
		{
			this.ChangeNotifications.Add(notification);
		}

		return notification;
	}

	/// <summary>Gets how many capability reads asked for the Print Capabilities too.</summary>
	public int PrintSchemaRequests { get; private set; }

	/// <summary>Gets or sets the default Print Ticket every printer reports, as UTF-8 XML.</summary>
	public byte[] DefaultPrintTicket { get; set; } = [];

	/// <summary>Gets or sets the Print Capabilities document every printer reports, as UTF-8 XML.</summary>
	public byte[] PrintCapabilities { get; set; } = [];

	/// <summary>Gets or sets an exception the Print Ticket calls throw, as for a driver without Print Ticket
	/// support.</summary>
	public Exception? PrintTicketFailure { get; set; }

	/// <summary>Gets the tickets the last <see cref="GetPrintCapabilities"/> call was given.</summary>
	public IReadOnlyList<byte[]>? LastPrintCapabilitiesTickets { get; private set; }

	/// <summary>Gets the starting DEVMODE the last <see cref="GetPrintCapabilities"/> call was given.</summary>
	public byte[]? LastPrintCapabilitiesDevMode { get; private set; }

	/// <summary>Returns <see cref="DefaultPrintTicket"/>.</summary>
	/// <param name="printerName">The printer name.</param>
	/// <returns>The ticket.</returns>
	public byte[] GetDefaultPrintTicket(string printerName)
	{
		return this.PrintTicketFailure is null ? this.DefaultPrintTicket : throw this.PrintTicketFailure;
	}

	/// <summary>Returns <see cref="PrintCapabilities"/>, recording the tickets.</summary>
	/// <param name="printerName">The printer name.</param>
	/// <param name="baseDevMode">The starting DEVMODE, which is recorded.</param>
	/// <param name="printTickets">The tickets.</param>
	/// <returns>The document.</returns>
	public byte[] GetPrintCapabilities(string printerName, byte[]? baseDevMode, IReadOnlyList<byte[]> printTickets)
	{
		this.LastPrintCapabilitiesTickets = printTickets;
		this.LastPrintCapabilitiesDevMode = baseDevMode;

		return this.PrintTicketFailure is null ? this.PrintCapabilities : throw this.PrintTicketFailure;
	}
}
