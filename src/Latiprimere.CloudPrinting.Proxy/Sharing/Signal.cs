namespace Latiprimere.CloudPrinting.Proxy.Sharing;

/// <summary>
/// Wakes one waiter, now or when it next waits, however often it is set in between.
/// </summary>
internal sealed class Signal : IDisposable
{
	private readonly SemaphoreSlim semaphore = new SemaphoreSlim(0, 1);  // Holds one while set

	/// <summary>
	/// Sets it.
	/// </summary>
	internal void Set()
	{
		try
		{
			this.semaphore.Release();
		}
		catch (Exception exception) when (exception is SemaphoreFullException or ObjectDisposedException)
		{
			// Set already, or no one waits any more
		}
	}

	/// <summary>
	/// Waits until it is set, or for a time.
	/// </summary>
	/// <param name="longest">The longest to wait.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes then.</returns>
	internal Task WaitAsync(TimeSpan longest, CancellationToken cancellationToken)
	{
		return this.semaphore.WaitAsync(longest, cancellationToken);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.semaphore.Dispose();
	}
}
