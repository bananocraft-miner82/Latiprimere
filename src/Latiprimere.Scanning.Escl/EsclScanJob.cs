using System.Runtime.CompilerServices;
using Latiprimere.Scanning.Escl.Protocol;
using Latiprimere.Scanning.Escl.Resources;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// A scan going on at a scanner reached over eSCL.
/// </summary>
/// <remarks>
/// A page of no bytes isn't a page, and the scanner's saying there are no more doesn't mean it scanned them all: the
/// scan's state says how it ended (docs/scanning-sources.md).
/// </remarks>
internal sealed class EsclScanJob : IScanJob
{
	/// <summary>How much of a page is read to recognise its format.</summary>
	private const int StartBytes = 4;

	private readonly EsclContext context; // The client and the rest
	private readonly Uri scannerUri;      // The scanner's normalised address
	private readonly Uri jobUri;          // The scan's
	private int documentRequests;         // Times the documents have been asked for
	private volatile bool isEnded;        // Whether it is known to have ended, so it needn't be stopped
	private volatile bool isCanceling;    // Whether it is being stopped from here, not yet answered
	private volatile bool isCanceled;     // Whether it was stopped from here
	private volatile Stream? current;     // The document given last, until it is closed

	/// <summary>
	/// Initialises a new instance of the <see cref="EsclScanJob"/> class.
	/// </summary>
	/// <param name="context">The client and the rest.</param>
	/// <param name="scannerUri">The scanner's normalised address.</param>
	/// <param name="jobUri">The scan's, at the scanner.</param>
	/// <param name="scannerId">The scanner's identifier.</param>
	/// <param name="options">The options it was started with, with nothing left to the scanner.</param>
	internal EsclScanJob(EsclContext context, Uri scannerUri, Uri jobUri, string scannerId, ScanOptions options)
	{
		this.context = context;
		this.scannerUri = scannerUri;
		this.jobUri = jobUri;
		this.Id = EsclAddress.GetJobId(jobUri.AbsolutePath);
		this.ScannerId = scannerId;
		this.Options = options;
	}

	/// <inheritdoc/>
	public string Id { get; }

	/// <inheritdoc/>
	public string ScannerId { get; }

	/// <inheritdoc/>
	public ScanOptions Options { get; }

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
	public async Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		// Before it is asked, as whoever reads the pages may see them stop before the answer comes
		this.isCanceling = true;

		try
		{
			int status = await this.context.Client.EndScanAsync(this.jobUri, cancellationToken).ConfigureAwait(false);

			switch (status)
			{
				case >= 200 and < 300:
					this.isCanceled = true;
					this.isEnded = true;

					return true;

				// It had finished, or the scanner has forgotten it since
				case 404 or 410:
					this.isEnded = true;

					return false;

				default:
					throw new ScanException(ExceptionMessages.FormatCancelRefused(this.scannerUri, status)) { NativeErrorCode = status };
			}
		}
		finally
		{
			this.isCanceling = false;
		}
	}

	/// <inheritdoc/>
	/// <remarks>A scan that can't be stopped is logged, not thrown: whoever disposes it can do nothing about it.</remarks>
	public async ValueTask DisposeAsync()
	{
		// Its connection first, as some scanners do one thing at a time
		if (this.current is Stream document)
		{
			await document.DisposeAsync().ConfigureAwait(false);
		}

		if (this.isEnded)
		{
			return;
		}

		using CancellationTokenSource timeout = new CancellationTokenSource(this.context.Client.Timings.CloseTimeout, this.context.TimeProvider);

		try
		{
			await this.CancelAsync(timeout.Token).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is ScanException or OperationCanceledException or ObjectDisposedException)
		{
			EsclLog.ScanNotEnded(this.context.Logger, this.scannerUri, exception);
		}

		// Not tried again if disposed again
		this.isEnded = true;
	}

	/// <summary>
	/// Reads the documents until the scanner has no more, closing each once the next is asked for or the caller stops.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The documents.</returns>
	private async IAsyncEnumerable<ScannedDocument> ReadDocumentsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
	{
		int number = 0;

		while (await this.GetNextAsync(cancellationToken).ConfigureAwait(false) is (ScanFormat format, Stream content))
		{
			number++;
			this.current = content;

			try
			{
				yield return new ScannedDocument
				{
					Number  = number,
					Format  = format,
					Content = content
				};
			}
			finally
			{
				this.current = null;
				await content.DisposeAsync().ConfigureAwait(false);
			}
		}

		await this.CheckEndAsync(number, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Waits for the next document, asking again while the scanner says it isn't ready.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The document, or <see langword="null"/> when there are no more.</returns>
	/// <exception cref="ScanException">The scan failed.</exception>
	private async Task<(ScanFormat Format, Stream Content)?> GetNextAsync(CancellationToken cancellationToken)
	{
		EsclTimings timings = this.context.Client.Timings;
		long started = this.context.TimeProvider.GetTimestamp();

		while (true)
		{
			EsclDocument answer;

			try
			{
				answer = await this.context.Client.GetNextDocumentAsync(this.jobUri, cancellationToken).ConfigureAwait(false);
			}
			catch (ScanException exception) when (this.IsCanceledFromHere())
			{
				throw this.CreateCanceled(exception);
			}

			if (answer.Content is not null)
			{
				return await this.OpenAsync(answer.Content, answer.Length, cancellationToken).ConfigureAwait(false);
			}

			switch (answer.Status)
			{
				case 404:
					return null;

				case 503 when this.context.TimeProvider.GetElapsedTime(started) < timings.PageTimeout:
					await Task.Delay(timings.RetryInterval, this.context.TimeProvider, cancellationToken).ConfigureAwait(false);
					break;

				case 503:
					throw new ScanException(ExceptionMessages.FormatScannerStalled(this.jobUri, timings.PageTimeout.TotalSeconds)) { NativeErrorCode = 503 };

				default:
					throw await this.CreatePageFailureAsync(answer.Status, cancellationToken).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// Reads the start of a page, to tell its format and that there is one.
	/// </summary>
	/// <param name="content">The page, disposed here unless it is returned.</param>
	/// <param name="length">How many bytes it has, if the scanner says.</param>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The page, or <see langword="null"/> if it has no bytes.</returns>
	/// <exception cref="ScanException">It is neither a JPEG nor a PDF, or is too large.</exception>
	private async Task<(ScanFormat Format, Stream Content)?> OpenAsync(Stream content, long? length, CancellationToken cancellationToken)
	{
		bool isGiven = false;

		try
		{
			if (length > this.Options.MaxDocumentBytes)
			{
				throw this.CreateTooLarge();
			}

			byte[] start = new byte[EsclScanJob.StartBytes];
			int read = await content.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);

			if (read == 0)
			{
				return null;
			}

			// By its first bytes, not by what the scanner calls it: a page of HTML could say anything
			ScanFormat format = start.AsSpan(0, read).StartsWith("%PDF"u8) ? ScanFormat.Pdf
				: start.AsSpan(0, read).StartsWith<byte>([0xFF, 0xD8, 0xFF]) ? ScanFormat.Jpeg
				: throw new ScanException(ExceptionMessages.FormatPageFormatUnknown(this.scannerUri));

			isGiven = true;

			return (format, new DocumentStream(start.AsMemory(0, read), content, this.Options.MaxDocumentBytes, this.CreateTooLarge, this.ExplainReadFailure));
		}
		finally
		{
			if (!isGiven)
			{
				await content.DisposeAsync().ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// Checks the scan ended because everything had been scanned.
	/// </summary>
	/// <param name="documents">How many documents it gave.</param>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>A task that completes once it is known to have.</returns>
	/// <exception cref="ScanException">It ended for another reason, or gave nothing.</exception>
	private async Task CheckEndAsync(int documents, CancellationToken cancellationToken)
	{
		if (this.isCanceled)
		{
			throw this.CreateCanceled();
		}

		(EsclStatus status, EsclJobState? state) = await this.WaitForEndAsync(cancellationToken).ConfigureAwait(false);
		this.isEnded = state is not (null or EsclJobState.Active);

		if (state is EsclJobState.Canceled || this.isCanceled)
		{
			throw this.CreateCanceled();
		}

		if (state is EsclJobState.Aborted || (state is null && status.State == ScannerState.Stopped))
		{
			throw this.CreateFailure(status, ExceptionMessages.FormatScanAborted(this.scannerUri), null);
		}

		if (documents == 0)
		{
			throw this.Options.Source == ScanSource.Feeder && status.FeederState == ScanFeederState.Empty
				? new ScanException(ExceptionMessages.FormatFeederEmpty(this.scannerUri)) { Reason = ScanFailureReason.FeederEmpty }
				: this.CreateFailure(status, ExceptionMessages.FormatNoPages(this.scannerUri), null);
		}

		if (state is not EsclJobState.Completed)
		{
			// Not listed any more, or still said to be going on though there is nothing left of it
			EsclLog.EndNotConfirmed(this.context.Logger, this.scannerUri, documents);
		}
	}

	/// <summary>
	/// Reads the status until it says how the scan ended, up to <see cref="EsclTimings.EndTimeout"/>.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The last status, and the scan's state in it, or <see langword="null"/> if it isn't listed.</returns>
	/// <exception cref="ScanException">The status couldn't be read, so how it ended isn't known.</exception>
	private async Task<(EsclStatus Status, EsclJobState? State)> WaitForEndAsync(CancellationToken cancellationToken)
	{
		EsclTimings timings = this.context.Client.Timings;
		long started = this.context.TimeProvider.GetTimestamp();

		while (true)
		{
			bool isLast = this.context.TimeProvider.GetElapsedTime(started) >= timings.EndTimeout;

			try
			{
				EsclStatus status = await this.context.Client.GetStatusAsync(this.scannerUri, cancellationToken).ConfigureAwait(false);
				EsclJobState? state = status.FindJob(this.Id);

				if (isLast || state is not EsclJobState.Active)
				{
					return (status, state);
				}
			}
			catch (ScanException exception) when (!isLast)
			{
				// Perhaps busy finishing: asked again
				EsclLog.StatusUnreadable(this.context.Logger, this.scannerUri, exception);
			}

			await Task.Delay(timings.EndInterval, this.context.TimeProvider, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Says why the scanner had an error in place of a page.
	/// </summary>
	/// <param name="answered">The HTTP status it answered with.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>What to throw.</returns>
	private async Task<ScanException> CreatePageFailureAsync(int answered, CancellationToken cancellationToken)
	{
		string message = ExceptionMessages.FormatPageFailed(this.scannerUri, answered);

		try
		{
			EsclStatus status = await this.context.Client.GetStatusAsync(this.scannerUri, cancellationToken).ConfigureAwait(false);
			EsclJobState? state = status.FindJob(this.Id);
			this.isEnded = state is not (null or EsclJobState.Active);

			return state is EsclJobState.Canceled || this.IsCanceledFromHere() ? this.CreateCanceled() : this.CreateFailure(status, message, answered);
		}
		catch (ScanException exception)
		{
			EsclLog.StatusUnreadable(this.context.Logger, this.scannerUri, exception);

			return this.IsCanceledFromHere() ? this.CreateCanceled(exception) : new ScanException(message) { NativeErrorCode = answered };
		}
	}

	/// <summary>
	/// Creates the failure of a scan, for what the scanner's status says if that explains it.
	/// </summary>
	/// <param name="status">The scanner's status.</param>
	/// <param name="message">The message otherwise.</param>
	/// <param name="answered">The HTTP status it answered with, if that was how it failed.</param>
	/// <returns>What to throw.</returns>
	private ScanException CreateFailure(EsclStatus status, string message, int? answered)
	{
		return EsclFailures.FromStatus(this.scannerUri, status, this.Options.Source == ScanSource.Feeder, message, answered);
	}

	/// <summary>
	/// Tells whether the scan was stopped from here, or is being.
	/// </summary>
	/// <returns>Whether it was.</returns>
	private bool IsCanceledFromHere()
	{
		return this.isCanceled || this.isCanceling;
	}

	/// <summary>
	/// Creates the failure of a scan that was cancelled.
	/// </summary>
	/// <param name="cause">What reading it failed with, if that is how it showed.</param>
	/// <returns>What to throw.</returns>
	private ScanException CreateCanceled(ScanException? cause = null)
	{
		string message = ExceptionMessages.FormatScanCanceled(this.scannerUri);

		return cause is null
			? new ScanException(message) { Reason = ScanFailureReason.Canceled }
			: new ScanException(message, cause) { Reason = ScanFailureReason.Canceled };
	}

	/// <summary>
	/// Says what a failure to read a page means, where it is more than that.
	/// </summary>
	/// <param name="failure">The failure.</param>
	/// <returns>What to throw in its place, or <see langword="null"/> to leave it.</returns>
	private ScanException? ExplainReadFailure(ScanException failure)
	{
		return this.IsCanceledFromHere() ? this.CreateCanceled(failure) : null;
	}

	/// <summary>
	/// Creates the failure of a document over the limit.
	/// </summary>
	/// <returns>What to throw.</returns>
	private ScanException CreateTooLarge()
	{
		return new ScanException(ExceptionMessages.FormatDocumentTooLarge(this.scannerUri, this.Options.MaxDocumentBytes));
	}
}
