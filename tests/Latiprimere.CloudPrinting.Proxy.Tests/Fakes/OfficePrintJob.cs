using System.Globalization;

namespace Latiprimere.CloudPrinting.Proxy.Tests.Fakes;

/// <summary>
/// A job on a printer in the office.
/// </summary>
internal sealed class OfficePrintJob : IPrintJob
{
	private readonly OfficePrinter printer;  // Its printer

	/// <summary>
	/// Initialises a new instance of the <see cref="OfficePrintJob"/> class.
	/// </summary>
	/// <param name="printer">Its printer.</param>
	/// <param name="number">Its number.</param>
	internal OfficePrintJob(OfficePrinter printer, int number)
	{
		this.printer = printer;
		this.Number = number;
	}

	/// <summary>
	/// Gets its number.
	/// </summary>
	internal int Number { get; }

	/// <inheritdoc/>
	public string Id
	{
		get
		{
			return this.Number.ToString(CultureInfo.InvariantCulture);
		}
	}

	/// <inheritdoc/>
	public string PrinterId
	{
		get
		{
			return this.printer.Info.Id;
		}
	}

	/// <summary>
	/// Gets or sets its state.
	/// </summary>
	internal PrintJobState State { get; set; }

	/// <summary>
	/// Gets how often it was asked how it stands.
	/// </summary>
	internal int TimesAsked { get; private set; }

	/// <inheritdoc/>
	public Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		this.printer.ThrowIfOff();
		this.TimesAsked++;

		return Task.FromResult(new PrintJobStatus { JobId = this.Id, State = this.State, ImpressionsCompleted = this.State == PrintJobState.Completed ? 3 : 0, Timestamp = DateTimeOffset.UtcNow });
	}

	/// <inheritdoc/>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		this.printer.ThrowIfOff();
		this.State = PrintJobState.Canceled;

		return Task.FromResult(true);
	}
}
