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

	/// <inheritdoc/>
	public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException("The fake printer doesn't print.");
	}

	/// <inheritdoc/>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IPrintJob?>(null);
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
