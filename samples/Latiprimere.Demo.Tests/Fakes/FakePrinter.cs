using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A printer whose answers the test sets, and whose status watch gives what the test writes to <see cref="StatusFeed"/>.
/// </summary>
internal class FakePrinter : IPrinter
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FakePrinter"/> class.
	/// </summary>
	/// <param name="info">The printer, as listed.</param>
	public FakePrinter(PrinterInfo info)
	{
		this.Info = info;
	}

	/// <inheritdoc/>
	public PrinterInfo Info { get; }

	/// <inheritdoc/>
	public PrintOptionKinds AppliedOptions { get; set; } = PrintOptionKinds.Copies | PrintOptionKinds.Duplex;

	/// <summary>Gets or sets what <see cref="GetCapabilitiesAsync"/> gives.</summary>
	public PrinterCapabilities Capabilities { get; set; } = new PrinterCapabilities();

	/// <summary>Gets or sets what <see cref="GetDetailsAsync"/> gives, or null for details with the ID only.</summary>
	public PrinterDetails? Details { get; set; }

	/// <summary>Gets or sets what <see cref="GetStatusAsync"/> gives, or null for the listed state.</summary>
	public PrinterStatus? Status { get; set; }

	/// <summary>Gets or sets an exception every read throws, or null.</summary>
	public Exception? Failure { get; set; }

	/// <summary>Gets or sets the printable area <see cref="GetPrintableAreaAsync"/> gives for a size, or null for none.</summary>
	public Func<MediaSize, PrintableArea?>? PrintableAreaFor { get; set; }

	/// <summary>Gets the statuses the watch gives, as the test writes them.</summary>
	public Channel<PrinterStatus> StatusFeed { get; } = Channel.CreateUnbounded<PrinterStatus>();

	/// <summary>Gets the messages the printer was asked to identify itself with.</summary>
	public List<string?> IdentifyMessages { get; } = [];

	/// <summary>Gets how many times the status was watched.</summary>
	public int WatchCount { get; private set; }

	/// <summary>Gets a value indicating whether the last watch has ended.</summary>
	public bool WatchEnded { get; private set; }

	/// <summary>Gets the jobs submitted, in order.</summary>
	public List<SubmittedJob> Submitted { get; } = [];

	/// <summary>Gets the options each test page was printed with, in order.</summary>
	public List<PrintOptions> TestPages { get; } = [];

	/// <summary>Gets or sets an exception submitting throws, or null.</summary>
	public Exception? SubmitFailure { get; set; }

	/// <summary>Gets the jobs given back, in order.</summary>
	public List<FakePrintJob> Jobs { get; } = [];

	/// <inheritdoc/>
	public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(content);

		if (this.SubmitFailure != null)
		{
			throw this.SubmitFailure;
		}

		// Read now, as a print system reads it before the caller may dispose the stream
		using MemoryStream document = new MemoryStream();

		content.Content.CopyTo(document);
		this.Submitted.Add(new SubmittedJob(content.Format, document.ToArray(), content.Password, options));

		return Task.FromResult<IPrintJob>(this.NewJob());
	}

	/// <summary>Gets the jobs of several documents submitted, each document as it was read.</summary>
	public List<IReadOnlyList<SubmittedJob>> SubmittedTogether { get; } = [];

	/// <inheritdoc/>
	public Task<IPrintJob> SubmitAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(documents);

		if (this.SubmitFailure != null)
		{
			throw this.SubmitFailure;
		}

		List<SubmittedJob> read = [];

		foreach (PrintContent content in documents)
		{
			using MemoryStream document = new MemoryStream();

			content.Content.CopyTo(document);
			read.Add(new SubmittedJob(content.Format, document.ToArray(), content.Password, options));
		}

		this.SubmittedTogether.Add(read);

		return Task.FromResult<IPrintJob>(this.NewJob());
	}

	/// <inheritdoc/>
	public Task<IPrintJob> PrintTestPageAsync(PrintOptions options, CancellationToken cancellationToken = default)
	{
		if (this.SubmitFailure != null)
		{
			throw this.SubmitFailure;
		}

		this.TestPages.Add(options);

		return Task.FromResult<IPrintJob>(this.NewJob());
	}

	/// <summary>
	/// Adds a job the printer knows, as one submitted earlier, to look up.
	/// </summary>
	/// <param name="jobId">The job's ID.</param>
	/// <returns>The job.</returns>
	public FakePrintJob AddJob(string jobId)
	{
		FakePrintJob job = new FakePrintJob(jobId, this.Info.Id);

		this.Jobs.Add(job);

		return job;
	}

	/// <summary>Gets the IDs of jobs the print system has forgotten, which <see cref="GetJobAsync"/> doesn't find.</summary>
	public HashSet<string> Forgotten { get; } = [];

	/// <summary>Gets or sets the jobs the printer's queue lists.</summary>
	public List<PrintJobInfo> QueueJobs { get; set; } = [];

	/// <summary>Gets the queries the queue was listed with.</summary>
	public List<PrintJobQuery?> QueueQueries { get; } = [];

	/// <summary>Gets or sets what listing the queue throws, or null.</summary>
	public Exception? QueueFailure { get; set; }

	/// <inheritdoc/>
	public Task<IReadOnlyList<PrintJobInfo>> GetJobsAsync(PrintJobQuery? query = null, CancellationToken cancellationToken = default)
	{
		this.QueueQueries.Add(query);

		return this.QueueFailure != null
			? Task.FromException<IReadOnlyList<PrintJobInfo>>(this.QueueFailure)
			: Task.FromResult<IReadOnlyList<PrintJobInfo>>(this.QueueJobs.ToList());
	}

	/// <summary>Gets or sets what looking a job up throws, or null.</summary>
	public Exception? JobLookupFailure { get; set; }

	/// <inheritdoc/>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		if (this.JobLookupFailure != null)
		{
			throw this.JobLookupFailure;
		}

		// Its own jobs, unless forgotten, as a print system forgets finished ones
		FakePrintJob? job = this.Forgotten.Contains(jobId) ? null : this.Jobs.Find(listed => listed.Id == jobId);

		return Task.FromResult<IPrintJob?>(job);
	}

	/// <inheritdoc/>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		this.ThrowIfFailing();

		return Task.FromResult(this.Capabilities);
	}

	/// <inheritdoc/>
	public Task<PrinterStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		this.ThrowIfFailing();

		return Task.FromResult(this.Status ?? new PrinterStatus
		{
			PrinterId = this.Info.Id,
			State = this.Info.State,
			Timestamp = DateTimeOffset.Now,
		});
	}

	/// <inheritdoc/>
	public async IAsyncEnumerable<PrinterStatus> WatchStatusAsync(TimeSpan pollInterval, [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		this.ThrowIfFailing();
		this.WatchCount++;
		this.WatchEnded = false;

		try
		{
			await foreach (PrinterStatus status in this.StatusFeed.Reader.ReadAllAsync(cancellationToken))
			{
				yield return status;
			}
		}
		finally
		{
			this.WatchEnded = true;
		}
	}

	/// <inheritdoc/>
	public Task<PrinterDetails> GetDetailsAsync(CancellationToken cancellationToken = default)
	{
		this.ThrowIfFailing();

		return Task.FromResult(this.Details ?? new PrinterDetails { PrinterId = this.Info.Id });
	}

	/// <inheritdoc/>
	public Task<PrintableArea?> GetPrintableAreaAsync(MediaSize size, CancellationToken cancellationToken = default)
	{
		this.ThrowIfFailing();

		return Task.FromResult(this.PrintableAreaFor?.Invoke(size));
	}

	/// <inheritdoc/>
	public Task IdentifyAsync(string? message = null, CancellationToken cancellationToken = default)
	{
		this.ThrowIfFailing();
		this.IdentifyMessages.Add(message);

		return Task.CompletedTask;
	}

	/// <summary>
	/// Makes the next job.
	/// </summary>
	/// <returns>The job.</returns>
	private FakePrintJob NewJob()
	{
		FakePrintJob job = new FakePrintJob((this.Jobs.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), this.Info.Id);

		this.Jobs.Add(job);

		return job;
	}

	/// <summary>
	/// Throws the failure the test set, if any.
	/// </summary>
	private void ThrowIfFailing()
	{
		if (this.Failure != null)
		{
			throw this.Failure;
		}
	}
}
