namespace Latiprimere;

/// <summary>
/// Watches one request for a device that stops taking part: each write of the request's body must finish within the
/// stall timeout, and so must the wait for an answer once the whole body is sent, and each read of the answer's body.
/// The whole answer must also come within a response deadline of the body being sent, so a device that sends it a
/// byte at a time, each just within the stall timeout, can't hold the request for hours. Otherwise the request is
/// cancelled.
/// </summary>
/// <remarks>
/// The time between writes isn't counted, so a document rendered page by page as it is sent (ADR 0035) may take as
/// long as it needs to render. A write that doesn't finish means the device has stopped reading what it was sent.
/// </remarks>
internal sealed class StallWatch : IDisposable
{
	/// <summary>
	/// The longest the whole answer may take once the body is sent, unless the caller gives another limit: 100
	/// seconds, HttpClient's own default for a request.
	/// </summary>
	internal static readonly TimeSpan DefaultResponseDeadline = TimeSpan.FromSeconds(100);

	private readonly CancellationTokenSource source;   // Cancels the request, for the caller, on a stall or past the deadline
	private readonly CancellationTokenSource stall;    // Cancels the request once a write, wait or read has taken too long
	private readonly CancellationTokenSource deadline; // Cancels the request once the answer has taken too long
	private readonly CancellationToken callerToken;    // The caller's own token
	private readonly Lock gate = new Lock();         // Keeps the timers from being set once the sources are disposed
	private volatile bool isAwaitingResponse;        // Backs IsAwaitingResponse
	private bool isDisposed;                         // Whether the source is disposed

	/// <summary>
	/// Initialises a new instance of the <see cref="StallWatch"/> class.
	/// </summary>
	/// <param name="stallTimeout">The longest a write, or the wait for an answer, may take.</param>
	/// <param name="callerToken">The caller's token, which cancels the request as well.</param>
	/// <param name="responseDeadline">The longest the whole answer may take once the body is sent; the stall timeout
	/// if that is longer. <see langword="null"/> for <see cref="DefaultResponseDeadline"/>.</param>
	/// <param name="timeProvider">The clock the stall timeout and the deadline run on, or <see langword="null"/> for
	/// the system's.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="stallTimeout"/> or
	/// <paramref name="responseDeadline"/> is not positive, or is longer than about 24 days.</exception>
	public StallWatch(TimeSpan stallTimeout, CancellationToken callerToken, TimeSpan? responseDeadline = null, TimeProvider? timeProvider = null)
	{
		StallWatch.ValidateStallTimeout(stallTimeout);
		TimeSpan answerDeadline = responseDeadline ?? StallWatch.DefaultResponseDeadline;
		StallWatch.ValidateStallTimeout(answerDeadline);
		TimeProvider clock = timeProvider ?? TimeProvider.System;

		// A linked source can't be given a clock, so each timer has a source of its own, made on the clock, and the
		// request's token is linked to both and the caller's
		this.StallTimeout     = stallTimeout;
		this.ResponseDeadline = answerDeadline > stallTimeout ? answerDeadline : stallTimeout;
		this.callerToken      = callerToken;
		this.stall            = new CancellationTokenSource(Timeout.InfiniteTimeSpan, clock);
		this.deadline         = new CancellationTokenSource(Timeout.InfiniteTimeSpan, clock);
		this.source           = CancellationTokenSource.CreateLinkedTokenSource(callerToken, this.stall.Token, this.deadline.Token);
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
	/// Gets the token that cancels the request, when the caller cancels or the device stalls.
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
	/// Gets a value indicating whether the request was cancelled because the device stalled, rather than by the
	/// caller.
	/// </summary>
	public bool HasStalled
	{
		get
		{
			// Only the timers cancel the source without the caller's token being cancelled first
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
	public TransferStalledException CreateStalledException(Exception? innerException)
	{
		return this.HasMissedDeadline
			? new TransferStalledException(isAwaitingResponse: true, this.ResponseDeadline, innerException)
			: new TransferStalledException(this.IsAwaitingResponse, this.StallTimeout, innerException);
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
	/// Starts timing a read of the answer's body, once its headers have come: a device that stops partway through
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
	/// Stops the timers and releases them.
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
			this.stall.Dispose();
			this.deadline.Dispose();
		}
	}

	/// <summary>
	/// Sets when the request is cancelled, unless it already has been or the watch is disposed: a write may still be
	/// finishing when the request ends, as when a device answers before reading the whole body.
	/// </summary>
	/// <param name="delay">The time from now, or <see cref="Timeout.InfiniteTimeSpan"/> for never.</param>
	private void SetTimer(TimeSpan delay)
	{
		lock (this.gate)
		{
			if (!this.isDisposed && !this.source.IsCancellationRequested)
			{
				this.stall.CancelAfter(delay);
			}
		}
	}
}
