using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Latiprimere.Windows.Interop;

namespace Latiprimere.Windows.Gdi;

/// <summary>
/// Closes the windows a driver opens on this thread, once a token is cancelled. The call that shows them gives no other
/// way, and blocks the thread until they are closed.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class DriverWindowCloser : IDisposable
{
	/// <summary>How long to wait before asking again: a window may only now be opening, or wait for one it opened.</summary>
	private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

	private readonly uint threadId;                           // The thread the driver's windows are on
	private readonly CancellationTokenRegistration cancelled; // Starts the timer
	private readonly Timer timer;                             // Asks the windows to close, until they have

	/// <summary>
	/// Initialises a new instance of the <see cref="DriverWindowCloser"/> class, for the calling thread's windows.
	/// </summary>
	/// <param name="cancellationToken">The token.</param>
	public DriverWindowCloser(CancellationToken cancellationToken)
	{
		this.threadId = UserNative.GetCurrentThreadId();
		this.timer = new Timer(_ => this.CloseWindows());
		this.cancelled = cancellationToken.Register(() => this.timer.Change(TimeSpan.Zero, DriverWindowCloser.Interval));
	}

	/// <summary>
	/// Stops closing windows. The thread has none of the driver's left.
	/// </summary>
	public void Dispose()
	{
		// First, so nothing starts the timer after it is gone
		this.cancelled.Dispose();
		this.timer.Dispose();
	}

	/// <summary>
	/// Asks every window of the thread that takes input to close.
	/// </summary>
	private void CloseWindows()
	{
		UserNative.EnumThreadWindows(this.threadId, &DriverWindowCloser.Close, 0);
	}

	/// <summary>
	/// Asks one window to close.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="parameter">Not used.</param>
	/// <returns>1, to go on to the next.</returns>
	[UnmanagedCallersOnly]
	private static int Close(nint window, nint parameter)
	{
		if (UserNative.IsWindowVisible(window) && UserNative.IsWindowEnabled(window))
		{
			UserNative.PostMessage(window, UserNative.CloseMessage, 0, 0);
		}

		return 1;
	}
}
