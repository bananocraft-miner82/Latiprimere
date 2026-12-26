namespace Latiprimere.Outbox.Sending;

/// <summary>
/// One printer's place in the sender: the loop that sends its jobs one at a time, and what wakes it.
/// </summary>
internal sealed class PrinterQueue
{
	private readonly object sync = new object();                       // Guards the signal
	private TaskCompletionSource signal = PrinterQueue.CreateSignal();  // Set to wake the loop
	private int retryNow;                                               // 1 once told to try at once

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterQueue"/> class.
	/// </summary>
	/// <param name="printerId">The printer.</param>
	public PrinterQueue(string printerId)
	{
		this.PrinterId = printerId;
	}

	/// <summary>
	/// Gets the printer.
	/// </summary>
	public string PrinterId { get; }

	/// <summary>
	/// Gets or sets the loop, once started.
	/// </summary>
	public Task Running { get; set; } = Task.CompletedTask;

	/// <summary>
	/// Gets a task that completes when the loop is woken.
	/// </summary>
	public Task Signalled
	{
		get
		{
			lock (this.sync)
			{
				return this.signal.Task;
			}
		}
	}

	/// <summary>
	/// Wakes the loop, to look at its jobs again.
	/// </summary>
	public void Wake()
	{
		lock (this.sync)
		{
			this.signal.TrySetResult();
		}
	}

	/// <summary>
	/// Wakes the loop, to try its next job at once.
	/// </summary>
	public void RetryNow()
	{
		Volatile.Write(ref this.retryNow, 1);
		this.Wake();
	}

	/// <summary>
	/// Readies the signal for the loop's next wait, before it looks at its jobs, so a wake while it looks isn't lost.
	/// </summary>
	public void Reset()
	{
		lock (this.sync)
		{
			if (this.signal.Task.IsCompleted)
			{
				this.signal = PrinterQueue.CreateSignal();
			}
		}
	}

	/// <summary>
	/// Takes the request to try at once, if there is one.
	/// </summary>
	/// <returns>Whether there was.</returns>
	public bool TakeRetryNow()
	{
		return Interlocked.Exchange(ref this.retryNow, 0) == 1;
	}

	/// <summary>
	/// Makes a signal.
	/// </summary>
	/// <returns>The signal, not set.</returns>
	private static TaskCompletionSource CreateSignal()
	{
		return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
	}
}
