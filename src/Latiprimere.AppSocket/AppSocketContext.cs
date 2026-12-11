using Latiprimere.Ipp.Connections;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.AppSocket;

/// <summary>
/// The settings and services the print system shares with its printers and jobs, copied from
/// <see cref="AppSocketOptions"/> when it is created.
/// </summary>
internal sealed class AppSocketContext : IDisposable
{
	/// <summary>The default wait before trying again a printer that turned the connection away.</summary>
	internal static readonly TimeSpan DefaultRetryInterval = TimeSpan.FromSeconds(1);

	private readonly CancellationTokenSource stopping = new CancellationTokenSource(); // Cancelled when disposed
	private long lastJobId;                                                            // The last job number given

	/// <summary>Gets the longest wait for a connection to open.</summary>
	public required TimeSpan ConnectTimeout { get; init; }

	/// <summary>Gets how long to keep trying a printer that turns the connection away.</summary>
	public required TimeSpan BusyRetryDuration { get; init; }

	/// <summary>Gets the longest a printer may go without taking any more of a job.</summary>
	public required TimeSpan UploadStallTimeout { get; init; }

	/// <summary>Gets the longest wait for the printer to close the connection once a job is sent.</summary>
	public required TimeSpan CloseTimeout { get; init; }

	/// <summary>Gets a value indicating whether reading a printer's status connects to it.</summary>
	public required bool CheckConnectionForStatus { get; init; }

	/// <summary>Gets the wait before trying again a printer that turned the connection away.</summary>
	public TimeSpan RetryInterval { get; init; } = AppSocketContext.DefaultRetryInterval;

	/// <summary>Gets the connector that opens connections, IPv6 and IPv4 together.</summary>
	public HappyEyeballsConnector Connector { get; init; } = HappyEyeballsConnector.CreateDefault();

	/// <summary>Gets the clock.</summary>
	public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

	/// <summary>Gets where the print system logs.</summary>
	public ILogger Logger { get; init; } = NullLogger.Instance;

	/// <summary>Gets a token cancelled when the print system is disposed, which stops jobs being sent.</summary>
	public CancellationToken Stopping
	{
		get
		{
			return this.stopping.Token;
		}
	}

	/// <summary>Gets a value indicating whether the print system has been disposed.</summary>
	public bool IsDisposed
	{
		get
		{
			return this.stopping.IsCancellationRequested;
		}
	}

	/// <summary>
	/// Creates the context from the options, with the system's clock and connections.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="logger">Where to log.</param>
	/// <returns>The context.</returns>
	public static AppSocketContext Create(AppSocketOptions options, ILogger logger)
	{
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(logger);

		return new AppSocketContext
		{
			ConnectTimeout           = options.ConnectTimeout,
			BusyRetryDuration        = options.BusyRetryDuration,
			UploadStallTimeout       = options.UploadStallTimeout,
			CloseTimeout             = options.CloseTimeout,
			CheckConnectionForStatus = options.CheckConnectionForStatus,
			Logger                   = logger
		};
	}

	/// <summary>
	/// Gives the next job its number, counted within the print system, from which its identifier is made.
	/// </summary>
	/// <returns>The number.</returns>
	public long NextJobNumber()
	{
		return Interlocked.Increment(ref this.lastJobId);
	}

	/// <summary>
	/// Throws if the print system has been disposed.
	/// </summary>
	/// <exception cref="ObjectDisposedException">It has.</exception>
	public void ThrowIfDisposed()
	{
		ObjectDisposedException.ThrowIf(this.IsDisposed, typeof(AppSocketPrintSystem));
	}

	/// <summary>
	/// Stops jobs being sent, as the print system is disposed.
	/// </summary>
	/// <remarks>
	/// The source isn't disposed itself, as jobs still finishing read its token; it has no timer to release.
	/// </remarks>
	public void Dispose()
	{
		this.stopping.Cancel();
	}
}
