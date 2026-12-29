namespace Latiprimere.Outbox.Sending;

/// <summary>
/// What the outbox retries, and how long it waits (ADR 0088): only failures where nothing reached the printer, so a
/// job is never risked twice on paper.
/// </summary>
internal static class OutboxRetries
{
	/// <summary>
	/// IPP's <c>server-error-not-accepting-jobs</c>.
	/// </summary>
	internal const int NotAcceptingJobs = 0x0506;

	/// <summary>
	/// IPP's <c>server-error-busy</c>, once the print system's own busy retry has given up.
	/// </summary>
	internal const int Busy = 0x0507;

	/// <summary>
	/// The beginning of a printer found by its DNS-SD name, which stops being announced while it is off.
	/// </summary>
	internal const string DnsSdPrefix = "ipp:dnssd:";

	/// <summary>
	/// The prefix of a printer reached directly over IPP.
	/// </summary>
	internal const string IppPrefix = "ipp:";

	/// <summary>
	/// The prefix of a CUPS queue.
	/// </summary>
	internal const string CupsPrefix = "cups:";

	/// <summary>
	/// Gets whether an attempt that failed is worth trying again.
	/// </summary>
	/// <param name="exception">What the attempt threw.</param>
	/// <param name="printerId">The printer it was for.</param>
	/// <returns>Whether nothing reached the printer and trying later may succeed.</returns>
	public static bool IsWorthRetrying(Exception exception, string printerId)
	{
		ArgumentNullException.ThrowIfNull(exception);
		ArgumentNullException.ThrowIfNull(printerId);

		return exception switch
		{
			PrinterUnreachableException                                         => true,
			PrintAuthenticationException { IsCredentialUnavailable: true }      => true,
			PrinterNotFoundException                                            => printerId.StartsWith(OutboxRetries.DnsSdPrefix, StringComparison.Ordinal),
			PrintException { NativeErrorCode: OutboxRetries.Busy or OutboxRetries.NotAcceptingJobs } => OutboxRetries.IsIpp(printerId),
			_                                                                   => false
		};
	}

	/// <summary>
	/// Gets the wait after an attempt: doubling from the first wait up to the longest, cut by up to a fifth at random
	/// so jobs for many printers don't all try at once.
	/// </summary>
	/// <param name="attempts">The attempts so far, at least 1.</param>
	/// <param name="settings">The waits.</param>
	/// <param name="random">A number from 0 up to 1.</param>
	/// <returns>The wait.</returns>
	public static TimeSpan GetWait(int attempts, OutboxSenderSettings settings, double random)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(attempts, 1);
		ArgumentNullException.ThrowIfNull(settings);

		TimeSpan wait = settings.FirstWait;

		for (int attempt = 1; attempt < attempts && wait < settings.LongestWait; attempt++)
		{
			wait *= 2;
		}

		if (wait > settings.LongestWait)
		{
			wait = settings.LongestWait;
		}

		return wait * (0.8 + (0.2 * Math.Clamp(random, 0, 1)));
	}

	/// <summary>
	/// Checks whether a printer is reached over IPP, directly or through CUPS, so its <see cref="PrintException.NativeErrorCode"/>
	/// is an IPP status. Other print systems give codes of their own: a Windows queue's 1287, IPP's busy, is
	/// <c>ERROR_UNIDENTIFIED_ERROR</c>.
	/// </summary>
	/// <param name="printerId">The printer's ID.</param>
	/// <returns>Whether its print system is IPP or CUPS.</returns>
	private static bool IsIpp(string printerId)
	{
		return printerId.StartsWith(OutboxRetries.IppPrefix, StringComparison.Ordinal) || printerId.StartsWith(OutboxRetries.CupsPrefix, StringComparison.Ordinal);
	}
}
