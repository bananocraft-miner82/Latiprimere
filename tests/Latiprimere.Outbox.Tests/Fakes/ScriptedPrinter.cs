using System.Text;

namespace Latiprimere.Outbox.Tests.Fakes;

/// <summary>
/// A printer that records what it is sent, and fails, or waits, when told to.
/// </summary>
internal sealed class ScriptedPrinter : IPrinter
{
	private readonly object sync = new object();                      // Guards the submissions
	private readonly List<(IReadOnlyList<string> Documents, PrintOptions Options)> submissions = [];

	/// <summary>
	/// Initialises a new instance of the <see cref="ScriptedPrinter"/> class.
	/// </summary>
	/// <param name="printerId">Its identifier.</param>
	public ScriptedPrinter(string printerId)
	{
		this.Info = new PrinterInfo { Id = printerId, Name = printerId };
	}

	/// <inheritdoc/>
	public PrinterInfo Info { get; }

	/// <summary>
	/// Gets or sets what each submission throws, once it is recorded; <see langword="null"/> to print.
	/// </summary>
	public Exception? Failure { get; set; }

	/// <summary>
	/// Gets or sets what each submission waits for before it ends, as a printer taking a long job does.
	/// </summary>
	public TaskCompletionSource? Gate { get; set; }

	/// <summary>
	/// Gets what it has been sent: each submission's documents, as ASCII, and options.
	/// </summary>
	public IReadOnlyList<(IReadOnlyList<string> Documents, PrintOptions Options)> Submissions
	{
		get
		{
			lock (this.sync)
			{
				return [.. this.submissions];
			}
		}
	}

	/// <inheritdoc/>
	public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		return this.SubmitAsync([content], options, cancellationToken);
	}

	/// <inheritdoc/>
	public async Task<IPrintJob> SubmitAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		List<string> texts = [];

		foreach (PrintContent document in documents)
		{
			using MemoryStream copy = new MemoryStream();
			await document.Content.CopyToAsync(copy, cancellationToken);
			texts.Add(Encoding.ASCII.GetString(copy.ToArray()));
		}

		int number;

		lock (this.sync)
		{
			this.submissions.Add((texts, options));
			number = this.submissions.Count;
		}

		if (this.Gate is TaskCompletionSource gate)
		{
			await gate.Task.WaitAsync(cancellationToken);
		}

		if (this.Failure is Exception failure)
		{
			throw failure;
		}

		return new ScriptedPrintJob($"job-{number}", this.Info.Id);
	}

	/// <inheritdoc/>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <inheritdoc/>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <inheritdoc/>
	public Task<PrinterStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <summary>
	/// Waits, in real time, until it has been sent a number of jobs.
	/// </summary>
	/// <param name="count">How many.</param>
	/// <returns>A task that completes once it has.</returns>
	/// <exception cref="TimeoutException">It hadn't, within 10 seconds.</exception>
	public async Task WaitForSubmissionsAsync(int count)
	{
		DateTime giveUp = DateTime.UtcNow.AddSeconds(10);

		while (this.Submissions.Count < count)
		{
			if (DateTime.UtcNow > giveUp)
			{
				throw new TimeoutException($"{this.Info.Id} was sent {this.Submissions.Count} jobs, not {count}.");
			}

			await Task.Delay(5);
		}
	}

	/// <summary>
	/// A job the scripted printer took.
	/// </summary>
	/// <param name="Id">Its identifier.</param>
	/// <param name="PrinterId">Its printer's.</param>
	private sealed record ScriptedPrintJob(string Id, string PrinterId) : IPrintJob
	{
		/// <inheritdoc/>
		public Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(new PrintJobStatus { JobId = this.Id, State = PrintJobState.Pending, Timestamp = DateTimeOffset.UnixEpoch });
		}

		/// <inheritdoc/>
		public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(false);
		}
	}
}
