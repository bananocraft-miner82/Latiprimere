namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// Where offices' printers, jobs and documents are kept. The package includes a store in files, for an application on one
/// server. An application on several servers implements this over a database or blob storage they share.
/// </summary>
/// <remarks>
/// <para>What is stored is encrypted before it gets here, so a store never sees a document or a job's settings. It must
/// give back exactly the bytes it was given.</para>
/// <para>Each printer has a number that only goes up. Adding a job, and saving one, each take the printer's next number,
/// which becomes the job's <see cref="StoredCloudJob.Version"/>; adding also makes it the job's
/// <see cref="StoredCloudJob.JobId"/>. A number is never used twice, even once the job that had it is deleted.</para>
/// <para>Names are in lower case, and only have letters, digits, full stops, hyphens and underscores. Everything must be
/// safe to call from many requests at once.</para>
/// <para>In a minor version this may gain members, with a default implementation, so a store goes on working.</para>
/// </remarks>
public interface ICloudPrintStore
{
	/// <summary>
	/// Reads every office's printers.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The printers.</returns>
	Task<IReadOnlyList<StoredCloudPrinter>> GetPrintersAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Reads one printer.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The printer, or <see langword="null"/> if it isn't stored.</returns>
	Task<StoredCloudPrinter?> FindPrinterAsync(string officeId, string printerName, CancellationToken cancellationToken);

	/// <summary>
	/// Adds or replaces a printer, if nobody else has since it was read.
	/// </summary>
	/// <param name="printer">The printer. Its <see cref="StoredCloudPrinter.Version"/> is the one that was read, or 0 for a
	/// printer that isn't stored yet. It is stored with a higher one.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>False, with nothing changed, if the stored version isn't the one given.</returns>
	Task<bool> SavePrinterAsync(StoredCloudPrinter printer, CancellationToken cancellationToken);

	/// <summary>
	/// Deletes a printer, its jobs and their documents. It does nothing if the printer isn't stored. A document for it may
	/// be on its way into <see cref="AddDocumentAsync"/>: that mustn't stop the printer from being deleted, and the job
	/// is then refused by <see cref="AddJobAsync"/>.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>A task that completes once they are gone.</returns>
	Task DeletePrinterAsync(string officeId, string printerName, CancellationToken cancellationToken);

	/// <summary>
	/// Reads a printer's jobs, oldest first.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="includeFinished">Whether to read jobs with <see cref="StoredCloudJob.IsFinished"/> set too.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The jobs.</returns>
	Task<IReadOnlyList<StoredCloudJob>> GetJobsAsync(string officeId, string printerName, bool includeFinished, CancellationToken cancellationToken);

	/// <summary>
	/// Reads one job.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="jobId">The job's number.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The job, or <see langword="null"/> if that printer has no such job.</returns>
	Task<StoredCloudJob?> FindJobAsync(string officeId, string printerName, int jobId, CancellationToken cancellationToken);

	/// <summary>
	/// Stores a document, before the job it belongs to is added. A document whose job is never added, because the
	/// application stopped in between, should be deleted later.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="key">The <see cref="StoredCloudJob.Key"/> its job will have.</param>
	/// <param name="document">The document, to be read once to its end. If reading fails, nothing is kept.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>A task that completes once all of it is stored for good.</returns>
	Task AddDocumentAsync(string officeId, string printerName, string key, Stream document, CancellationToken cancellationToken);

	/// <summary>
	/// Opens a document.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="key">The job's <see cref="StoredCloudJob.Key"/>.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The document, which the caller disposes, or <see langword="null"/> if it isn't stored.</returns>
	Task<Stream?> OpenDocumentAsync(string officeId, string printerName, string key, CancellationToken cancellationToken);

	/// <summary>
	/// Deletes a document. It does nothing if it isn't stored.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="key">The job's <see cref="StoredCloudJob.Key"/>.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>A task that completes once it is gone.</returns>
	Task DeleteDocumentAsync(string officeId, string printerName, string key, CancellationToken cancellationToken);

	/// <summary>
	/// Adds a job, giving it the printer's next number, if the printer is stored. That has to be checked in one step with
	/// adding it, as the printer can be deleted while a document comes in: a job left behind would print later, on
	/// another printer that is shared under the same name.
	/// </summary>
	/// <param name="job">The job, whose <see cref="StoredCloudJob.JobId"/> and <see cref="StoredCloudJob.Version"/> are
	/// ignored.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The job as stored for good, with its number, or <see langword="null"/>, with nothing changed, if the
	/// printer isn't stored.</returns>
	Task<StoredCloudJob?> AddJobAsync(StoredCloudJob job, CancellationToken cancellationToken);

	/// <summary>
	/// Replaces a job, if nobody else has since it was read, giving it the printer's next number as its version.
	/// </summary>
	/// <param name="job">The job, with the <see cref="StoredCloudJob.Version"/> that was read.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The job as stored for good, or <see langword="null"/>, with nothing changed, if the stored version isn't
	/// the one given or the job is gone.</returns>
	Task<StoredCloudJob?> SaveJobAsync(StoredCloudJob job, CancellationToken cancellationToken);

	/// <summary>
	/// Deletes a job and its document. It does nothing if the job isn't stored.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="jobId">The job's number.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>A task that completes once it is gone.</returns>
	Task DeleteJobAsync(string officeId, string printerName, int jobId, CancellationToken cancellationToken);

	/// <summary>
	/// Waits until a printer's latest number is higher than one given, because a job was added or saved, by any server.
	/// The printer may not be stored yet. A store that can't be told of changes can look every second or so.
	/// </summary>
	/// <param name="officeId">The office.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="after">The number.</param>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The printer's latest number, at once if it is higher already.</returns>
	Task<int> WaitForChangeAsync(string officeId, string printerName, int after, CancellationToken cancellationToken);
}
