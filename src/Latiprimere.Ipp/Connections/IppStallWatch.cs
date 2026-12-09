namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Watches one request for a printer that stops taking part: each write of the request's body must finish within the
/// stall timeout, and so must the wait for an answer once the whole body is sent, and each read of the answer's body.
/// The whole answer must also come within a response deadline of the body being sent, so a printer that sends it a
/// byte at a time, each just within the stall timeout, can't hold the request for hours. Otherwise the request is
/// cancelled.
/// </summary>
/// <remarks>
/// The time between writes isn't counted, so a document rendered page by page as it is sent (ADR 0035) may take as
/// long as it needs to render. A write that doesn't finish means the printer has stopped reading what it was sent.
/// </remarks>
internal sealed class IppStallWatch : IDisposable
{
	private readonly CancellationTokenSource source;   // Cancels the request, for the caller, on a stall or past the deadline
	private readonly CancellationTokenSource deadline; // Cancels the request once the answer has taken too long
	private readonly CancellationToken callerToken;    // The caller's own token
	private readonly Lock gate = new Lock();         // Keeps the timer from being set once the source is disposed
	private volatile bool isAwaitingResponse;        // Backs IsAwaitingResponse
	private bool isDisposed;                         // Whether the source is disposed

	/// <summary>
	/// Initialises a new instance of the <see cref="IppStallWatch"/> class.
	/// </summary>
	/// <param name="stallTimeout">The longest a write, or the wait for an answer, may take.</param>
	/// <param name="callerToken">The caller's token, which cancels the request as well.</param>
	/// <param name="responseDeadline">The longest the whole answer may take once the body is sent; the stall timeout
	/// if that is longer. <see langword="null"/> for <see cref="SharpIppClientAdapter.DefaultResponseTimeout"/>, the
	/// limit on every other request.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="stallTimeout"/> or
	/// <paramref name="responseDeadline"/> is not positive, or is longer than about 24 days.</exception>
	public IppStallWatch(TimeSpan stallTimeout, CancellationToken callerToken, TimeSpan? responseDeadline = null)
	{
		IppStallWatch.ValidateStallTimeout(stallTimeout);
		TimeSpan answerDeadline = responseDeadline ?? SharpIppClientAdapter.DefaultResponseTimeout;
		IppStallWatch.ValidateStallTimeout(answerDeadline);

		this.StallTimeout     = stallTimeout;
		this.ResponseDeadline = answerDeadline > stallTimeout ? answerDeadline : stallTimeout;
		this.callerToken      = callerToken;
		this.deadline         = new CancellationTokenSource();
		this.source           = CancellationTokenSource.CreateLinkedTokenSource(callerToken, this.deadline.Token);
	}

	/// <summary>
	/// Gets the longest a write, or the wait for an answer, may take.
	/// </summary>
	public TimeSpan StallTimeout { get; }

	/// <summary>
	/// Gets the longest the whole answer may take once the body is sent: never shorter than the stall timeout.
	/// </summary>
	public TimeSpan ResponseDeadline { get; }

	/// <summary>
	/// Gets the token that cancels the request, when the caller cancels or the printer stalls.
	/// </summary>
	public CancellationToken Token
	{
		get
		{
			return this.source.Token;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the whole body has been sent, so what is being waited for is the answer.
	/// </summary>
	public bool IsAwaitingResponse
	{
		get
		{
			return this.isAwaitingResponse;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the request was cancelled because the printer stalled, rather than by the
	/// caller.
	/// </summary>
	public bool HasStalled
	{
		get
		{
			// Only the timer cancels the source without the caller's token being cancelled first
			return this.source.IsCancellationRequested && !this.callerToken.IsCancellationRequested;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the request was cancelled because the answer took longer than the response
	/// deadline, rather than by the caller or a single stall.
	/// </summary>
	public bool HasMissedDeadline
	{
		get
		{
			return this.deadline.IsCancellationRequested && !this.callerToken.IsCancellationRequested;
		}
	}

	/// <summary>
	/// Creates the exception for a request the watch cancelled, naming the limit that ran out.
	/// </summary>
	/// <param name="innerException">How the cancelled request failed.</param>
	/// <returns>The exception.</returns>
	public IppTransferStalledException CreateStalledException(Exception? innerException)
	{
		return this.HasMissedDeadline
			? new IppTransferStalledException(isAwaitingResponse: true, this.ResponseDeadline, innerException)
			: new IppTransferStalledException(this.IsAwaitingResponse, this.StallTimeout, innerException);
	}

	/// <summary>
	/// Checks a stall timeout is one the watch accepts.
	/// </summary>
	/// <param name="stallTimeout">The timeout to check.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="stallTimeout"/> is not positive, or is longer than
	/// about 24 days.</exception>
	internal static void ValidateStallTimeout(TimeSpan stallTimeout)
	{
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(stallTimeout, TimeSpan.Zero);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(stallTimeout, TimeSpan.FromMilliseconds(int.MaxValue));
	}

	/// <summary>
	/// Starts timing a write.
	/// </summary>
	public void StartWrite()
	{
		this.SetTimer(this.StallTimeout);
	}

	/// <summary>
	/// Stops timing a write that has finished.
	/// </summary>
	public void EndWrite()
	{
		this.SetTimer(Timeout.InfiniteTimeSpan);
	}

	/// <summary>
	/// Records that the whole body is sent, and starts timing the wait for the answer, and the whole answer.
	/// </summary>
	public void EndBody()
	{
		this.isAwaitingResponse = true;
		this.SetTimer(this.StallTimeout);

		lock (this.gate)
		{
			if (!this.isDisposed)
			{
				this.deadline.CancelAfter(this.ResponseDeadline);
			}
		}
	}

	/// <summary>
	/// Starts timing a read of the answer's body, once its headers have come: a printer that stops partway through
	/// its answer holds the request as surely as one that never answers.
	/// </summary>
	public void StartRead()
	{
		this.SetTimer(this.StallTimeout);
	}

	/// <summary>
	/// Stops timing a read of the answer's body that has finished, or the wait for the answer once its headers have
	/// come.
	/// </summary>
	public void EndRead()
	{
		this.SetTimer(Timeout.InfiniteTimeSpan);
	}

	/// <summary>
	/// Stops the timer and releases it.
	/// </summary>
	public void Dispose()
	{
		lock (this.gate)
		{
			if (this.isDisposed)
			{
				return;
			}

			this.isDisposed = true;
			this.source.Dispose();
			this.deadline.Dispose();
		}
	}

	/// <summary>
	/// Sets when the request is cancelled, unless it already has been or the watch is disposed: a write may still be
	/// finishing when the request ends, as when a printer answers before reading the whole body.
	/// </summary>
	/// <param name="delay">The time from now, or <see cref="Timeout.InfiniteTimeSpan"/> for never.</param>
	private void SetTimer(TimeSpan delay)
	{
		lock (this.gate)
		{
			if (!this.isDisposed && !this.source.IsCancellationRequested)
			{
				this.source.CancelAfter(delay);
			}
		}
	}
}
