using Latiprimere.Designer.Printing;

namespace Latiprimere.Designer.Tests.Fakes;

/// <summary>
/// Printing without a print system: the printers and paper it's given, and the jobs it's sent, kept.
/// </summary>
internal sealed class FakePrinting : IPrinting
{
	/// <summary>Gets the printers found, the default first.</summary>
	public List<PrinterInfo> Printers { get; } = new List<PrinterInfo>();

	/// <summary>Gets the paper each printer takes, by its ID.</summary>
	public Dictionary<string, IReadOnlyList<MediaSize>> Paper { get; } = new Dictionary<string, IReadOnlyList<MediaSize>>(StringComparer.Ordinal);

	/// <summary>Gets or sets why printing fails, or <see langword="null"/> when it doesn't.</summary>
	public string? PrintFails { get; set; }

	/// <summary>Gets the jobs sent: the printer, the PDF and the options.</summary>
	public List<(string PrinterId, byte[] Pdf, PrintOptions Options)> Sent { get; } = [];

	/// <summary>
	/// Makes a printer.
	/// </summary>
	/// <param name="id">Its ID, which is also its name.</param>
	/// <returns>The printer.</returns>
	public static PrinterInfo Printer(string id)
	{
		return new PrinterInfo { Id = id, Name = id };
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<PrinterInfo>>(this.Printers);
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<MediaSize>> GetPaperAsync(string printerId, MediaSize designedOn, CancellationToken cancellationToken)
	{
		return Task.FromResult(this.Paper.TryGetValue(printerId, out IReadOnlyList<MediaSize>? sizes) ? sizes : (IReadOnlyList<MediaSize>)[]);
	}

	/// <inheritdoc/>
	public Task PrintAsync(string printerId, byte[] pdf, PrintOptions options, CancellationToken cancellationToken)
	{
		if (this.PrintFails is string why)
		{
			throw new PrintException(why);
		}

		this.Sent.Add((printerId, pdf, options));

		return Task.CompletedTask;
	}
}
