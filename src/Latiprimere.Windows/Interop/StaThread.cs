namespace Latiprimere.Windows.Interop;

/// <summary>
/// Runs work that shows a window on a thread of its own, in a single-threaded apartment, as drivers' windows expect.
/// </summary>
internal static class StaThread
{
	/// <summary>
	/// Runs work on a new thread.
	/// </summary>
	/// <typeparam name="T">What it gives.</typeparam>
	/// <param name="work">The work, which may block.</param>
	/// <param name="cancellationToken">The token the work watches, so its cancellation is told from a failure.</param>
	/// <returns>What it gives, or its failure.</returns>
	internal static Task<T> RunAsync<T>(Func<T> work, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(work);

		// Whoever awaits it goes on elsewhere, so this thread can end
		TaskCompletionSource<T> completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

		Thread thread = new Thread(() =>
		{
			try
			{
				completion.SetResult(work());
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				completion.SetCanceled(cancellationToken);
			}
			catch (Exception exception)
			{
				completion.SetException(exception);
			}
		})
		{
			// It doesn't keep an app that is closing alive
			IsBackground = true,
			Name = "Latiprimere driver window"
		};

		// Only Windows has apartments; elsewhere the work itself says it isn't supported
		thread.TrySetApartmentState(ApartmentState.STA);
		thread.Start();

		return completion.Task;
	}
}
