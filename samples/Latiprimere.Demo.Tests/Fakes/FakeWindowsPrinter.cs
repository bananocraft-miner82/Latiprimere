using Latiprimere.Windows;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A Windows queue's printer, with the driver's documents the test sets.
/// </summary>
internal sealed class FakeWindowsPrinter : FakePrinter, IWindowsPrinter
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FakeWindowsPrinter"/> class.
	/// </summary>
	/// <param name="info">The printer, as listed.</param>
	public FakeWindowsPrinter(PrinterInfo info)
		: base(info)
	{
	}

	/// <inheritdoc/>
	public string QueueName
	{
		get
		{
			return this.Info.Name;
		}
	}

	/// <summary>Gets or sets the Print Capabilities document.</summary>
	public string PrintCapabilities { get; set; } = "<psf:PrintCapabilities />";

	/// <summary>Gets or sets the default Print Ticket.</summary>
	public string DefaultPrintTicket { get; set; } = "<psf:PrintTicket />";

	/// <inheritdoc/>
	public Task<string> GetPrintCapabilitiesAsync(string? printTicket = null, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(this.PrintCapabilities);
	}

	/// <inheritdoc/>
	public Task<string> GetDefaultPrintTicketAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(this.DefaultPrintTicket);
	}
}
