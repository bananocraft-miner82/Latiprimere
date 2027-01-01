using Latiprimere.Scanning.Escl.Protocol;
using Latiprimere.Scanning.Escl.Resources;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// A scanner reached over eSCL.
/// </summary>
internal sealed class EsclScanner : IScanner
{
	private readonly EsclContext context;                // The client and the rest
	private readonly Uri scannerUri;                     // Its normalised address
	private volatile EsclCapabilities latestCapabilities; // As last read, for a scan's settings

	/// <summary>
	/// Initialises a new instance of the <see cref="EsclScanner"/> class.
	/// </summary>
	/// <param name="context">The client and the rest.</param>
	/// <param name="scannerUri">Its normalised address.</param>
	/// <param name="info">What it is.</param>
	/// <param name="capabilities">What it can do, as read when it was looked up.</param>
	internal EsclScanner(EsclContext context, Uri scannerUri, ScannerInfo info, EsclCapabilities capabilities)
	{
		this.context = context;
		this.scannerUri = scannerUri;
		this.Info = info;
		this.latestCapabilities = capabilities;
	}

	/// <inheritdoc/>
	public ScannerInfo Info { get; }

	/// <inheritdoc/>
	public async Task<ScannerCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		EsclCapabilities capabilities = await this.context.Client.GetCapabilitiesAsync(this.scannerUri, cancellationToken).ConfigureAwait(false);
		this.latestCapabilities = capabilities;

		return capabilities.ToScannerCapabilities();
	}

	/// <inheritdoc/>
	public async Task<ScannerStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		EsclStatus status = await this.context.Client.GetStatusAsync(this.scannerUri, cancellationToken).ConfigureAwait(false);

		return new ScannerStatus
		{
			ScannerId   = this.Info.Id,
			State       = status.State,
			FeederState = status.FeederState,
			Timestamp   = this.context.TimeProvider.GetUtcNow()
		};
	}

	/// <inheritdoc/>
	/// <remarks>
	/// <para>
	/// The feeder's state is read before it is scanned from: asked to scan an empty one, a Canon TS7500i stops until
	/// someone clears it at its panel (docs/scanning-sources.md).
	/// </para>
	/// <para>
	/// The status is read once it says the scan has started, too: a stopped or busy one may say so of a scan that never
	/// does.
	/// </para>
	/// </remarks>
	public async Task<IScanJob> StartScanAsync(ScanOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(options);

		// The catalog chooses what is left to the scanner, the same way for every scan system
		if (options.Source == ScanSource.Automatic || options.ColorMode == ScanColorMode.Automatic || options.Resolution is null)
		{
			throw new NotSupportedException(ExceptionMessages.OptionsNotSettled);
		}

		EsclCapabilities capabilities = this.latestCapabilities;
		bool isFromFeeder = options.Source == ScanSource.Feeder;

		EsclSource source = (!isFromFeeder ? capabilities.Platen : options.Duplex ? capabilities.FeederDuplex : capabilities.FeederSimplex)
			?? throw new NotSupportedException(ExceptionMessages.FormatSourceNotSupported(this.scannerUri));

		if (isFromFeeder)
		{
			this.ThrowIfFeederNotReady(await this.context.Client.GetStatusAsync(this.scannerUri, cancellationToken).ConfigureAwait(false));
		}

		byte[] settings = ScanSettingsWriter.Write(options, source, capabilities.Version);

		cancellationToken.ThrowIfCancellationRequested();

		// Never cancelled itself: the scan could have started, and only the answer says where to stop it
		Task<(int Status, string? Location)> starting = this.context.Client.StartScanAsync(this.scannerUri, settings, CancellationToken.None);
		(int Status, string? Location) answer;

		try
		{
			answer = await starting.WaitAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			_ = this.EndAbandonedAsync(starting, options);

			throw;
		}

		if (answer.Status != 201)
		{
			throw await this.CreateRefusalAsync(answer.Status, isFromFeeder, cancellationToken).ConfigureAwait(false);
		}

		EsclScanJob job = this.CreateJob(answer.Location, options) ?? throw new ScanException(ExceptionMessages.FormatJobAddressMissing(this.scannerUri));

		try
		{
			await this.CheckStartedAsync(job, isFromFeeder, cancellationToken).ConfigureAwait(false);
		}
		catch
		{
			await job.DisposeAsync().ConfigureAwait(false);

			throw;
		}

		return job;
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		return this as T;
	}

	/// <summary>
	/// Refuses to scan from a feeder that is empty or stopped.
	/// </summary>
	/// <param name="status">The scanner's status.</param>
	/// <exception cref="ScanException">It is.</exception>
	private void ThrowIfFeederNotReady(EsclStatus status)
	{
		if (status.FeederState == ScanFeederState.Jammed)
		{
			throw EsclFailures.FromStatus(this.scannerUri, status, isFromFeeder: true, ExceptionMessages.FormatScannerStopped(this.scannerUri), null);
		}

		if (status.FeederState == ScanFeederState.Empty)
		{
			throw new ScanException(ExceptionMessages.FormatFeederEmpty(this.scannerUri)) { Reason = ScanFailureReason.FeederEmpty };
		}
	}

	/// <summary>
	/// Makes the scan from the address the scanner gave it.
	/// </summary>
	/// <param name="location">The address.</param>
	/// <param name="options">The options it was started with.</param>
	/// <returns>The scan, or <see langword="null"/> without a usable address.</returns>
	private EsclScanJob? CreateJob(string? location, ScanOptions options)
	{
		Uri? jobUri = EsclAddress.TryReadJobUri(this.scannerUri, location);

		return jobUri is null ? null : new EsclScanJob(this.context, this.scannerUri, jobUri, this.Info.Id, options);
	}

	/// <summary>
	/// Says why the scanner turned a scan down. Its status tells a busy scanner from settings it doesn't take, where the
	/// answer could be either.
	/// </summary>
	/// <param name="answered">The HTTP status it answered with.</param>
	/// <param name="isFromFeeder">Whether the scan is from the feeder.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>What to throw.</returns>
	private async Task<ScanException> CreateRefusalAsync(int answered, bool isFromFeeder, CancellationToken cancellationToken)
	{
		EsclStatus? status = await this.TryGetStatusAsync(cancellationToken).ConfigureAwait(false);

		if (status is { State: ScannerState.Stopped } || (isFromFeeder && status is { FeederState: ScanFeederState.Jammed }))
		{
			return EsclFailures.FromStatus(this.scannerUri, status, isFromFeeder, ExceptionMessages.FormatScannerStopped(this.scannerUri), answered);
		}

		return answered == 503 || status is { State: ScannerState.Processing }
			? EsclFailures.Busy(this.scannerUri, answered)
			: new ScanException(ExceptionMessages.FormatScanRefused(this.scannerUri, answered)) { NativeErrorCode = answered };
	}

	/// <summary>
	/// Checks a scan the scanner says has started did. A Canon TS7500i that is stopped, or has another scan going on, says
	/// so of one it gives up at once, and lists as aborted (docs/scanning-sources.md).
	/// </summary>
	/// <param name="job">The scan.</param>
	/// <param name="isFromFeeder">Whether it is from the feeder.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>A task that completes when it has been checked.</returns>
	/// <exception cref="ScanException">It didn't start, as the scanner is stopped or busy.</exception>
	private async Task CheckStartedAsync(EsclScanJob job, bool isFromFeeder, CancellationToken cancellationToken)
	{
		EsclStatus? status = await this.TryGetStatusAsync(cancellationToken).ConfigureAwait(false);

		EsclJobState? state = status?.FindJob(job.Id);

		if (status is { State: ScannerState.Stopped } && state is null or EsclJobState.Aborted)
		{
			throw EsclFailures.FromStatus(this.scannerUri, status, isFromFeeder, ExceptionMessages.FormatScannerStopped(this.scannerUri), null);
		}

		if (status is not null && state is EsclJobState.Aborted && status.HasActiveJob())
		{
			throw EsclFailures.Busy(this.scannerUri, 201);
		}

		// Anything else, or no answer now, is left for the scanner to say when asked for the first page
	}

	/// <summary>
	/// Reads the status where a scan can go on without it.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>The status, or <see langword="null"/> if it couldn't be read.</returns>
	private async Task<EsclStatus?> TryGetStatusAsync(CancellationToken cancellationToken)
	{
		try
		{
			return await this.context.Client.GetStatusAsync(this.scannerUri, cancellationToken).ConfigureAwait(false);
		}
		catch (ScanException exception)
		{
			EsclLog.StatusUnreadable(this.context.Logger, this.scannerUri, exception);

			return null;
		}
	}

	/// <summary>
	/// Stops a scan the caller gave up on before the scanner answered, if it started, so the scanner is free for others.
	/// </summary>
	/// <param name="starting">The answer to come.</param>
	/// <param name="options">The options it was started with.</param>
	/// <returns>A task that completes when that is done. It doesn't fail.</returns>
	private async Task EndAbandonedAsync(Task<(int Status, string? Location)> starting, ScanOptions options)
	{
		try
		{
			(int status, string? location) = await starting.ConfigureAwait(false);

			if (status == 201 && this.CreateJob(location, options) is EsclScanJob job)
			{
				await job.DisposeAsync().ConfigureAwait(false);
			}
		}
		catch (Exception exception) when (exception is ScanException or ObjectDisposedException or OperationCanceledException)
		{
			EsclLog.ScanNotEnded(this.context.Logger, this.scannerUri, exception);
		}
	}
}
