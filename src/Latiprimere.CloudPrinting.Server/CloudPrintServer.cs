using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.CloudPrinting.Server.Resources;

namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// The cloud's printers, for the application to manage. Get it from the service provider; printing goes through
/// <see cref="IPrinterCatalog"/>, as with any printer.
/// </summary>
public sealed class CloudPrintServer
{
	private readonly CloudPrintQueue queue;  // The printers and jobs

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintServer"/> class.
	/// </summary>
	/// <param name="queue">The printers and jobs.</param>
	internal CloudPrintServer(CloudPrintQueue queue)
	{
		this.queue = queue;
	}

	/// <summary>
	/// Makes the ID of an office's printer, such as <c>cloud:amsterdam/labels</c>, for <see cref="IPrinterCatalog"/>.
	/// </summary>
	/// <param name="officeId">The office's name.</param>
	/// <param name="printerName">The name the office shares the printer under.</param>
	/// <returns>The ID. The office may not have shared such a printer yet.</returns>
	/// <exception cref="ArgumentException">A name isn't 1 to 64 letters, digits, hyphens, underscores and full stops,
	/// beginning and ending with a letter or digit.</exception>
	public static string GetPrinterId(string officeId, string printerName)
	{
		ArgumentNullException.ThrowIfNull(officeId);
		ArgumentNullException.ThrowIfNull(printerName);

		return CloudNames.ToPrinterId
		(
			CloudNames.Normalize(officeId) ?? throw new ArgumentException(ExceptionMessages.NameNotValid, nameof(officeId)),
			CloudNames.Normalize(printerName) ?? throw new ArgumentException(ExceptionMessages.NameNotValid, nameof(printerName))
		);
	}

	/// <summary>
	/// Removes a printer that an office no longer has, with its jobs and their documents. One the office still shares
	/// comes back the next time it says so.
	/// </summary>
	/// <param name="printerId">The printer's ID.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>Whether there was such a printer.</returns>
	/// <exception cref="ArgumentException"><paramref name="printerId"/> isn't the ID of an office's printer.</exception>
	public Task<bool> RemovePrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(printerId);

		return CloudNames.TryParsePrinterId(printerId, out string? officeId, out string? printerName)
			? this.queue.RemovePrinterAsync(officeId, printerName, cancellationToken)
			: throw new ArgumentException(ExceptionMessages.FormatPrinterIdNotValid(printerId), nameof(printerId));
	}

	/// <summary>
	/// Removes all of an office's printers, with their jobs and documents. Stop the office signing in first, or it
	/// shares them again.
	/// </summary>
	/// <param name="officeId">The office's name.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>How many printers were removed.</returns>
	/// <exception cref="ArgumentException"><paramref name="officeId"/> isn't a valid name.</exception>
	public Task<int> RemoveOfficeAsync(string officeId, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(officeId);

		return this.queue.RemoveOfficeAsync
		(
			CloudNames.Normalize(officeId) ?? throw new ArgumentException(ExceptionMessages.NameNotValid, nameof(officeId)),
			cancellationToken
		);
	}
}
