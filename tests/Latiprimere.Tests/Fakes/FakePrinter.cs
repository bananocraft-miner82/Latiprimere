using Latiprimere.Tests.Builders;

namespace Latiprimere.Tests.Fakes;

/// <summary>
/// An in-memory printer that accepts every job.
/// </summary>
internal sealed class FakePrinter : IPrinter
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FakePrinter"/> class.
	/// </summary>
	/// <param name="info">The information the printer reports about itself.</param>
	public FakePrinter(PrinterInfo info)
	{
		this.Info = info;
	}

	/// <summary>
	/// Gets the information the printer reports about itself.
	/// </summary>
	public PrinterInfo Info { get; }

	/// <summary>
	/// Gets the settings this printer says it applies; by default every setting <see cref="PrintOptions"/> has.
	/// </summary>
	public PrintOptionKinds AppliedOptions { get; init; } = PrintOptionKinds.JobName
															| PrintOptionKinds.Copies
															| PrintOptionKinds.Duplex
															| PrintOptionKinds.Orientation
															| PrintOptionKinds.MediaSize
															| PrintOptionKinds.ColorMode
															| PrintOptionKinds.Scaling
															| PrintOptionKinds.InputTray
															| PrintOptionKinds.VendorOptions
															| PrintOptionKinds.OutputFile
															| PrintOptionKinds.PageRanges
															| PrintOptionKinds.Collate
															| PrintOptionKinds.Quality
															| PrintOptionKinds.Finishings
															| PrintOptionKinds.OutputBin
															| PrintOptionKinds.MediaType
															| PrintOptionKinds.Borderless;

	/// <summary>Gets the number of jobs submitted.</summary>
	public int SubmitCount { get; private set; }

	/// <summary>
	/// Accepts the document and returns a job that has already completed.
	/// </summary>
	/// <param name="content">The document to print. Not used.</param>
	/// <param name="options">The print options. Not used.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>A job that reports completion on its first status request.</returns>
	public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken)
	{
		// Hand back a job that has already finished
		this.SubmitCount++;
		PrintJobStatus completedStatus = new PrintJobStatusBuilder()
			.WithState(PrintJobState.Completed)
			.Build();

		IPrintJob job = new FakePrintJob(completedStatus)
		{
			PrinterId = this.Info.Id
		};

		return Task.FromResult(job);
	}

	/// <summary>Gets the lists of documents submitted as one job, in order.</summary>
	public List<IReadOnlyList<PrintContent>> SubmittedLists { get; } = [];

	/// <summary>Records the documents and hands back a job that has already finished.</summary>
	/// <param name="documents">The documents.</param>
	/// <param name="options">The options.</param>
	/// <param name="cancellationToken">The token.</param>
	/// <returns>The job.</returns>
	public Task<IPrintJob> SubmitAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		this.SubmittedLists.Add(documents);

		return this.SubmitAsync(documents[0], options, cancellationToken);
	}

	/// <summary>
	/// Finds no job, as a printer that has forgotten its jobs.
	/// </summary>
	/// <param name="jobId">The job's identifier. Not used.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns><see langword="null"/>.</returns>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken)
	{
		return Task.FromResult<IPrintJob?>(null);
	}

	/// <summary>Gets or sets the jobs the printer lists.</summary>
	public IReadOnlyList<PrintJobInfo> Jobs { get; set; } = [];

	/// <summary>Gets the queries the printer was asked to list jobs with.</summary>
	public List<PrintJobQuery?> JobQueries { get; } = [];

	/// <summary>Gets or sets a failure listing the jobs throws, or <see langword="null"/> to list them.</summary>
	public Exception? JobsFailureToThrow { get; set; }

	/// <summary>
	/// Records the query, then fails as set, or lists <see cref="Jobs"/>.
	/// </summary>
	/// <param name="query">The query, which is recorded.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The jobs.</returns>
	public Task<IReadOnlyList<PrintJobInfo>> GetJobsAsync(PrintJobQuery? query = null, CancellationToken cancellationToken = default)
	{
		this.JobQueries.Add(query);

		return this.JobsFailureToThrow is { } failure
			? Task.FromException<IReadOnlyList<PrintJobInfo>>(failure)
			: Task.FromResult(this.Jobs);
	}

	/// <summary>
	/// Returns capabilities that report nothing.
	/// </summary>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>Empty capabilities.</returns>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(new PrinterCapabilities());
	}

	/// <summary>Gets or sets the details the printer reports, or <see langword="null"/> for the default implementation's.</summary>
	public PrinterDetails? Details { get; set; }

	/// <summary>Gets or sets the printable area <see cref="GetPrintableAreaAsync"/> gives.</summary>
	public PrintableArea? PrintableArea { get; set; }

	/// <summary>Gets the sizes whose printable areas were read.</summary>
	public List<MediaSize> PrintableAreaSizes { get; } = [];

	/// <summary>Gets the messages the printer was asked to identify itself with, in order.</summary>
	public List<string?> IdentifyMessages { get; } = [];

	/// <summary>Gets how many test pages were printed.</summary>
	public int TestPageCount { get; private set; }

	/// <summary>
	/// Returns the details set, or the default implementation's.
	/// </summary>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The details.</returns>
	public Task<PrinterDetails> GetDetailsAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(this.Details ?? new PrinterDetails { PrinterId = this.Info.Id });
	}

	/// <summary>
	/// Records the size and returns the printable area set.
	/// </summary>
	/// <param name="size">The paper size.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The printable area.</returns>
	public Task<PrintableArea?> GetPrintableAreaAsync(MediaSize size, CancellationToken cancellationToken = default)
	{
		this.PrintableAreaSizes.Add(size);

		return Task.FromResult(this.PrintableArea);
	}

	/// <summary>
	/// Records the message.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>A completed task.</returns>
	public Task IdentifyAsync(string? message = null, CancellationToken cancellationToken = default)
	{
		this.IdentifyMessages.Add(message);

		return Task.CompletedTask;
	}

	/// <summary>
	/// Counts the page, and hands back a job that has finished.
	/// </summary>
	/// <param name="options">Not used.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The job.</returns>
	public Task<IPrintJob> PrintTestPageAsync(PrintOptions options, CancellationToken cancellationToken = default)
	{
		this.TestPageCount++;

		IPrintJob job = new FakePrintJob(new PrintJobStatusBuilder().WithState(PrintJobState.Completed).Build())
		{
			PrinterId = this.Info.Id
		};

		return Task.FromResult(job);
	}
}
