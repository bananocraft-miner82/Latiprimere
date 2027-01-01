using System.Collections.Concurrent;

namespace Latiprimere.CloudPrinting.Proxy.Tests.Fakes;

/// <summary>
/// A printer in the office, whose state and jobs the test decides.
/// </summary>
internal sealed class OfficePrinter : IPrinter
{
	private readonly ConcurrentDictionary<string, OfficePrintJob> jobs = new ConcurrentDictionary<string, OfficePrintJob>(StringComparer.Ordinal);  // Its jobs
	private int lastJob;  // The last job's number

	/// <summary>
	/// Initialises a new instance of the <see cref="OfficePrinter"/> class.
	/// </summary>
	/// <param name="id">Its ID.</param>
	internal OfficePrinter(string id)
	{
		this.Info = new PrinterInfo { Id = id, Name = "Labels", Location = "First floor", MakeAndModel = "Example LaserPrinter 9" };
	}

	/// <inheritdoc/>
	public PrinterInfo Info { get; set; }

	/// <summary>
	/// Gets or sets what it can do.
	/// </summary>
	internal PrinterCapabilities Capabilities { get; set; } = new PrinterCapabilities
	{
		DocumentFormats = [DocumentFormat.Pdf, DocumentFormat.Jpeg],
		DuplexModes     = [DuplexMode.OneSided, DuplexMode.LongEdge],
		MediaSizes      = [MediaSize.A4, MediaSize.Letter],
		MaxCopies       = 50
	};

	/// <summary>
	/// Gets or sets why it can't be reached, or <see langword="null"/> while it can.
	/// </summary>
	internal Exception? Failure { get; set; }

	/// <summary>
	/// Gets or sets the state its jobs begin in.
	/// </summary>
	internal PrintJobState FirstState { get; set; } = PrintJobState.Completed;

	/// <summary>
	/// Gets or sets its supplies.
	/// </summary>
	internal IReadOnlyList<PrinterSupply> Supplies { get; set; } = [];

	/// <summary>
	/// Gets the documents it was sent, with their settings, in order.
	/// </summary>
	internal ConcurrentQueue<(byte[] Document, PrintOptions Options)> Printed { get; } = new ConcurrentQueue<(byte[] Document, PrintOptions Options)>();

	/// <summary>
	/// Gets its jobs, the oldest first.
	/// </summary>
	internal IReadOnlyList<OfficePrintJob> Jobs
	{
		get
		{
			return this.jobs.Values.OrderBy(job => job.Number).ToList();
		}
	}

	/// <inheritdoc/>
	public PrintOptionKinds AppliedOptions { get; set; } = Enum.GetValues<PrintOptionKinds>().Aggregate((all, kind) => all | kind);

	/// <inheritdoc/>
	public async Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		this.ThrowIfOff();
		using MemoryStream copy = new MemoryStream();
		await content.Content.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
		this.Printed.Enqueue((copy.ToArray(), options));
		OfficePrintJob job = new OfficePrintJob(this, Interlocked.Increment(ref this.lastJob)) { State = this.FirstState };
		this.jobs[job.Id] = job;

		return job;
	}

	/// <inheritdoc/>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		this.ThrowIfOff();

		return Task.FromResult<IPrintJob?>(this.jobs.GetValueOrDefault(jobId));
	}

	/// <inheritdoc/>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		this.ThrowIfOff();

		return Task.FromResult(this.Capabilities);
	}

	/// <inheritdoc/>
	public Task<PrinterStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		this.ThrowIfOff();

		return Task.FromResult(new PrinterStatus { PrinterId = this.Info.Id, State = PrinterState.Idle, Supplies = this.Supplies, Timestamp = DateTimeOffset.UtcNow });
	}

	/// <summary>
	/// Forgets its jobs, as a printer that is turned off can.
	/// </summary>
	internal void Forget()
	{
		this.jobs.Clear();
	}

	/// <summary>
	/// Fails while it is off.
	/// </summary>
	internal void ThrowIfOff()
	{
		if (this.Failure is { } failure)
		{
			throw failure;
		}
	}
}
