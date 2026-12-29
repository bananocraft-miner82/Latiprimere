using Latiprimere.CloudPrinting.Server.Hosting;
using Latiprimere.CloudPrinting.Server.Operations;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.Ipp;
using Latiprimere.Ipp.Mapping;
using Latiprimere.Rendering;
using Microsoft.Extensions.Logging;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// Offices' printers as ordinary printers, whose jobs wait in the application until the office collects them. They are
/// IPP printers that the application asks without a network between.
/// </summary>
internal sealed class CloudPrintSystem : IPrintSystem, IDisposable
{
	private readonly CloudPrintQueue queue;          // The printers and jobs
	private readonly SharpIppClientAdapter client;   // Asks them, in this process
	private readonly IppPrintContext context;        // What every printer shares

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintSystem"/> class.
	/// </summary>
	/// <param name="queue">The printers and jobs.</param>
	/// <param name="pdfRasterizer">Converts PDFs for printers that don't take them, or <see langword="null"/>.</param>
	/// <param name="loggerFactory">The application's logger factory, or <see langword="null"/>.</param>
	internal CloudPrintSystem(CloudPrintQueue queue, IPdfRasterizer? pdfRasterizer, ILoggerFactory? loggerFactory)
	{
		this.queue = queue;

		this.client = new SharpIppClientAdapter
		(
			new HttpClient(new LocalIppMessageHandler(new ApplicationOperations(queue))) { Timeout = Timeout.InfiniteTimeSpan }
		);

		this.context = new IppPrintContext
		{
			Client                  = this.client,
			RequestingUserName      = queue.Options.UserName ?? Environment.UserName,
			DocumentFormats         = IppDocumentFormats.Standard,
			TimeProvider            = queue.TimeProvider,
			PdfRasterizer           = pdfRasterizer,
			ProtectsEveryRequest    = true,
			ForgottenJobsAreUnknown = true,
			Logger                  = IppLog.CreateLogger(loggerFactory)
		};
	}

	/// <inheritdoc/>
	public string Name
	{
		get
		{
			return "Cloud printing";
		}
	}

	/// <inheritdoc/>
	public bool IsSupported
	{
		get
		{
			return true;
		}
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		List<PrinterInfo> printers = [];

		foreach (CloudPrinter printer in await this.queue.GetPrintersAsync(cancellationToken).ConfigureAwait(false))
		{
			try
			{
				if (await this.ReadPrinterAsync(printer.OfficeId, printer.Name, cancellationToken).ConfigureAwait(false) is { } found)
				{
					printers.Add(found.Info);
				}
			}
			catch (PrintException exception)
			{
				// One office's nonsense mustn't hide the others' printers
				CloudPrintLog.PrinterUnreadable(this.context.Logger, printer.OfficeId, printer.Name, exception);
				printers.Add(new PrinterInfo { Id = CloudNames.ToPrinterId(printer.OfficeId, printer.Name), Name = $"{printer.OfficeId}/{printer.Name}", State = PrinterState.Unknown });
			}
		}

		return printers;
	}

	/// <inheritdoc/>
	public async Task<IPrinter?> FindPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(printerId);

		return CloudNames.TryParsePrinterId(printerId, out string? officeId, out string? printerName)
			&& await this.queue.FindPrinterAsync(officeId, printerName, cancellationToken).ConfigureAwait(false) is not null
			? await this.ReadPrinterAsync(officeId, printerName, cancellationToken).ConfigureAwait(false)
			: null;
	}

	/// <inheritdoc/>
	public Task<IPrinter?> FindDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IPrinter?>(null);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.client.Dispose();
	}

	/// <summary>
	/// Reads what is known of a printer.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The printer, or <see langword="null"/> if nothing is.</returns>
	private async Task<IppPrinter?> ReadPrinterAsync(string officeId, string printerName, CancellationToken cancellationToken)
	{
		Uri uri = new Uri(LocalIppMessageHandler.ToPrinterUri(officeId, printerName));
		PrinterDescriptionAttributes? attributes = await IppPrinterQueries
			.GetAttributesAsync(this.context, uri, IppRequestedAttributes.NetworkPrinterAttributes, cancellationToken)
			.ConfigureAwait(false);

		if (attributes is null)
		{
			return null;
		}

		PrinterInfo info = IppPrinterInfoMapper.ToPrinterInfo(attributes, CloudNames.ToPrinterId(officeId, printerName), $"{officeId}/{printerName}", isDefault: false);
		IReadOnlyCollection<string>? formats = IppValueReader.ReadReference(attributes.DocumentFormatSupported)?.Select(format => format.Value).ToList();
		IReadOnlyCollection<IppOperation>? operations = IppValueReader.ReadReference(attributes.OperationsSupported);

		return new IppPrinter(this.context, uri, info, formats, operations);
	}
}
