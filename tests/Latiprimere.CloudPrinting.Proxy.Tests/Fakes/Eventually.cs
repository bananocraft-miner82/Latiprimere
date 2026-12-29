namespace Latiprimere.CloudPrinting.Proxy.Tests.Fakes;

/// <summary>
/// Waits for what happens by itself.
/// </summary>
internal static class Eventually
{
	private static readonly TimeSpan Longest = TimeSpan.FromSeconds(10);  // When to give up

	/// <summary>
	/// Waits until something is so.
	/// </summary>
	/// <param name="condition">What.</param>
	/// <param name="what">What to say if it doesn't become so.</param>
	/// <returns>A task that completes once it is.</returns>
	/// <exception cref="TimeoutException">It didn't become so.</exception>
	internal static async Task TrueAsync(Func<Task<bool>> condition, string what)
	{
		DateTime giveUp = DateTime.UtcNow + Eventually.Longest;

		while (!await condition().ConfigureAwait(false))
		{
			if (DateTime.UtcNow > giveUp)
			{
				throw new TimeoutException($"Waited too long for {what}.");
			}

			await Task.Delay(10).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Waits until something is so.
	/// </summary>
	/// <param name="condition">What.</param>
	/// <param name="what">What to say if it doesn't become so.</param>
	/// <returns>A task that completes once it is.</returns>
	internal static Task TrueAsync(Func<bool> condition, string what)
	{
		return Eventually.TrueAsync(() => Task.FromResult(condition()), what);
	}

	/// <summary>
	/// Waits until a proxy's printer stands as it should with the cloud end.
	/// </summary>
	/// <param name="proxy">The proxy.</param>
	/// <param name="state">How it should.</param>
	/// <returns>The printer.</returns>
	internal static async Task<SharedPrinter> StandsAsync(CloudPrintProxy proxy, SharedPrinterState state)
	{
		await Eventually.TrueAsync(() => proxy.GetPrinters()[0].State == state, $"the printer to be {state}").ConfigureAwait(false);

		return proxy.GetPrinters()[0];
	}

	/// <summary>
	/// Waits until a job has a state.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="state">The state.</param>
	/// <returns>The job's status then.</returns>
	internal static async Task<PrintJobStatus> StandsAsync(IPrintJob job, PrintJobState state)
	{
		PrintJobStatus? last = null;

		try
		{
			await Eventually.TrueAsync
			(
				async () =>
				{
					last = await job.GetStatusAsync().ConfigureAwait(false);

					return last.State == state;
				},
				$"job {job.Id} to be {state}"
			).ConfigureAwait(false);
		}
		catch (TimeoutException exception)
		{
			throw new TimeoutException($"{exception.Message} It is {last?.State}: {last?.StateMessage}", exception);
		}

		return last!;
	}
}
