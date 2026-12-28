namespace Latiprimere;

/// <summary>
/// Cancels a request whose device stops taking part: it stops reading the body, doesn't answer once the body is
/// sent, or stops partway through its answer, for longer than the stall timeout, or takes longer than the response
/// deadline over its whole answer. Without it, a device that stalls partway through an upload holds the
/// request forever, as the HTTP client has no overall timeout.
/// </summary>
/// <remarks>
/// It limits a lack of progress, not the whole request, so a large job to a device that reads it only as fast as it
/// prints is never cut short while the device keeps reading.
/// </remarks>
internal sealed class StallGuardHandler : DelegatingHandler
{
	private readonly TimeSpan stallTimeout;      // The longest a write, or the wait for an answer, may take
	private readonly TimeSpan? responseDeadline; // The longest the whole answer may take, or null for the default
	private readonly TimeProvider? timeProvider; // The clock the limits run on, or null for the system's

	/// <summary>
	/// Initialises a new instance of the <see cref="StallGuardHandler"/> class.
	/// </summary>
	/// <param name="stallTimeout">The longest a write of a request's body, or the wait for the answer once it is sent,
	/// may take.</param>
	/// <param name="innerHandler">The handler that sends the requests.</param>
	/// <param name="responseDeadline">The longest the whole answer may take once the body is sent, or
	/// <see langword="null"/> for <see cref="StallWatch.DefaultResponseDeadline"/>; never less than the
	/// stall timeout.</param>
	/// <param name="timeProvider">The clock the stall timeout and the deadline run on, or <see langword="null"/> for
	/// the system's.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="stallTimeout"/> or
	/// <paramref name="responseDeadline"/> is not positive, or is longer than about 24 days.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="innerHandler"/> is <see langword="null"/>.</exception>
	public StallGuardHandler(TimeSpan stallTimeout, HttpMessageHandler innerHandler, TimeSpan? responseDeadline = null, TimeProvider? timeProvider = null)
		: base(innerHandler)
	{
		StallWatch.ValidateStallTimeout(stallTimeout);
		ArgumentNullException.ThrowIfNull(innerHandler);

		if (responseDeadline is TimeSpan answerDeadline)
		{
			StallWatch.ValidateStallTimeout(answerDeadline);
		}

		this.stallTimeout = stallTimeout;
		this.responseDeadline = responseDeadline;
		this.timeProvider = timeProvider;
	}

	/// <summary>
	/// Sends the request, cancelling it if the device stalls.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The response, whose body throws <see cref="TransferStalledException"/> as it is read if the device
	/// stops partway through it.</returns>
	/// <exception cref="TransferStalledException">The device stopped reading the body, or didn't answer once it
	/// was sent, for longer than the stall timeout.</exception>
	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);

		if (request.Content is null)
		{
			return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
		}

		StallWatch watch = new StallWatch(this.stallTimeout, cancellationToken, this.responseDeadline, this.timeProvider);
		HttpResponseMessage response;

		try
		{
			request.Content = new StallGuardedContent(request.Content, watch);
			response = await base.SendAsync(request, watch.Token).ConfigureAwait(false);
		}
		catch (Exception exception) when (watch.HasStalled)
		{
			// However the cancelled connection failed, the cause was the stall; the caller's own cancellation and
			// every other failure pass through unchanged
			watch.Dispose();

			throw watch.CreateStalledException(exception);
		}
		catch
		{
			watch.Dispose();

			throw;
		}

		// The headers have come, but the body is read after this returns: the watch goes with it, timing each read,
		// and is disposed with the answer
		watch.EndRead();
		response.Content = new StallGuardedResponseContent(response.Content, watch);

		return response;
	}
}
