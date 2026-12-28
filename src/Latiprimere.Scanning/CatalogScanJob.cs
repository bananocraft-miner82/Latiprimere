using System.Runtime.CompilerServices;
using Latiprimere.Scanning.Resources;
using Latiprimere.Scanning.Telemetry;

namespace Latiprimere.Scanning;

/// <summary>
/// The catalog's own scan, around a scan system's, as <see cref="CatalogScanner"/> is around its scanner. It gives the
/// documents only once, closes each before the next, and records a span for each and for cancelling.
/// </summary>
internal sealed class CatalogScanJob : IScanJob
{
	private readonly IScanJob job;          // The scan system's scan
	private readonly string scanSystemName; // Its scan system, as telemetry names it
	private int documentRequests;           // Times the documents have been asked for

	/// <summary>
	/// Initialises a new instance of the <see cref="CatalogScanJob"/> class.
	/// </summary>
	/// <param name="job">The scan system's scan.</param>
	/// <param name="scanSystemName">Its scan system's name.</param>
	internal CatalogScanJob(IScanJob job, string scanSystemName)
	{
		this.job = job;
		this.scanSystemName = scanSystemName;
	}

	/// <inheritdoc/>
	public string Id
	{
		get
		{
			return this.job.Id;
		}
	}

	/// <inheritdoc/>
	public string ScannerId
	{
		get
		{
			return this.job.ScannerId;
		}
	}

	/// <inheritdoc/>
	public ScanOptions Options
	{
		get
		{
			return this.job.Options;
		}
	}

	/// <inheritdoc/>
	public IAsyncEnumerable<ScannedDocument> GetDocumentsAsync(CancellationToken cancellationToken = default)
	{
		// Checked here, not in the iterator, so a second call fails where it's made
		if (Interlocked.Increment(ref this.documentRequests) > 1)
		{
			throw new InvalidOperationException(ExceptionMessages.DocumentsAlreadyRead);
		}

		return this.ReadDocumentsAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		return ScanTelemetry.TrackAsync
		(
			ScanTelemetry.CancelSpan,
			this.scanSystemName,
			this.job.ScannerId,
			async activity =>
			{
				activity?.SetTag(ScanTelemetry.JobIdTag, this.job.Id);
				bool isCanceled = await this.job.CancelAsync(cancellationToken).ConfigureAwait(false);
				activity?.SetTag(ScanTelemetry.CanceledTag, isCanceled);

				return isCanceled;
			},
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		// This one for IScanJob itself, so its documents are always closed and recorded
		return this as T ?? this.job.GetFeature<T>();
	}

	/// <inheritdoc/>
	public ValueTask DisposeAsync()
	{
		return this.job.DisposeAsync();
	}

	/// <summary>
	/// Reads the documents, closing each once the next is asked for or the caller stops.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The documents.</returns>
	private async IAsyncEnumerable<ScannedDocument> ReadDocumentsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
	{
		IAsyncEnumerator<ScannedDocument> documents = this.job.GetDocumentsAsync(cancellationToken).GetAsyncEnumerator(cancellationToken);

		await using (documents.ConfigureAwait(false))
		{
			// The token may come from WithCancellation, so it is this one, not GetDocumentsAsync's, that is watched
			while (await this.MoveNextAsync(documents, cancellationToken).ConfigureAwait(false))
			{
				ScannedDocument document = documents.Current;

				try
				{
					yield return document;
				}
				finally
				{
					await document.Content.DisposeAsync().ConfigureAwait(false);
				}
			}
		}
	}

	/// <summary>
	/// Waits for the next document, in a span of its own.
	/// </summary>
	/// <param name="documents">The scan system's documents.</param>
	/// <param name="cancellationToken">The caller's token, to tell its cancellation from a failure.</param>
	/// <returns>Whether there is another.</returns>
	private Task<bool> MoveNextAsync(IAsyncEnumerator<ScannedDocument> documents, CancellationToken cancellationToken)
	{
		return ScanTelemetry.TrackAsync
		(
			ScanTelemetry.GetDocumentSpan,
			this.scanSystemName,
			this.job.ScannerId,
			async activity =>
			{
				activity?.SetTag(ScanTelemetry.JobIdTag, this.job.Id);

				if (!await documents.MoveNextAsync().ConfigureAwait(false))
				{
					return false;
				}

				activity?.SetTag(ScanTelemetry.DocumentNumberTag, documents.Current.Number);
				ScanTelemetry.RecordDocument(this.scanSystemName, documents.Current.Format);

				return true;
			},
			cancellationToken
		);
	}
}
