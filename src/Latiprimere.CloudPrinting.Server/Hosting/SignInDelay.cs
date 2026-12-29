namespace Latiprimere.CloudPrinting.Server.Hosting;

/// <summary>
/// Holds refused sign-ins back. Only so many at once, so holding them doesn't use the server up.
/// </summary>
internal sealed class SignInDelay : IDisposable
{
	/// <summary>
	/// How long a refusal is held back.
	/// </summary>
	internal static readonly TimeSpan Duration = TimeSpan.FromSeconds(3);

	/// <summary>
	/// How many can be at once.
	/// </summary>
	internal const int MaxHeld = 100;

	private readonly SemaphoreSlim places = new SemaphoreSlim(SignInDelay.MaxHeld, SignInDelay.MaxHeld); // One for each held back
	private readonly TimeProvider timeProvider;  // The clock

	/// <summary>
	/// Initialises a new instance of the <see cref="SignInDelay"/> class.
	/// </summary>
	/// <param name="timeProvider">The clock.</param>
	internal SignInDelay(TimeProvider timeProvider)
	{
		this.timeProvider = timeProvider;
	}

	/// <summary>
	/// Holds a refusal back.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns><see langword="false"/>, at once, if too many are held back already.</returns>
	internal async Task<bool> WaitAsync(CancellationToken cancellationToken)
	{
		if (!await this.places.WaitAsync(TimeSpan.Zero, cancellationToken).ConfigureAwait(false))
		{
			return false;
		}

		try
		{
			await Task.Delay(SignInDelay.Duration, this.timeProvider, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			this.places.Release();
		}

		return true;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.places.Dispose();
	}
}
