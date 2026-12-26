using System.Buffers;
using System.Globalization;
using System.Net.Sockets;
using Latiprimere.AppSocket.Resources;

namespace Latiprimere.AppSocket;

/// <summary>
/// Sends jobs to printers over AppSocket, and checks whether a printer answers (ADR 0073, D5 and D7).
/// </summary>
/// <remarks>
/// <para>
/// A job's connection is opened IPv6 and IPv4 together, tried again while the printer turns it away, as one busy with
/// another computer does, and fails if the printer takes nothing for the stall timeout. Once the job is sent, the
/// sending side is shut down, and what the printer sends back is read and dropped until it closes the connection or
/// the close timeout runs out, as CUPS's <c>socket</c> backend does, so the printer can read the end of the job before
/// the connection goes.
/// </para>
/// <para>
/// A job cancelled while it is sent has its connection reset at once, rather than closed, so the printer gets no more
/// of it.
/// </para>
/// </remarks>
internal sealed class AppSocketTransport
{
	/// <summary>How much of a job is read and sent at a time.</summary>
	private const int BufferSize = 64 * 1024;

	private readonly AppSocketContext context; // Settings, connector, clock and logger

	/// <summary>
	/// Initialises a new instance of the <see cref="AppSocketTransport"/> class.
	/// </summary>
	/// <param name="context">The settings, connector, clock and logger.</param>
	public AppSocketTransport(AppSocketContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		this.context = context;
	}

	/// <summary>
	/// Sends a job's data to a printer, and closes the connection cleanly.
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="content">The data, read to its end.</param>
	/// <param name="cancellationToken">A token to stop sending, which resets the connection.</param>
	/// <returns>How many bytes were sent, and whether the printer closed the connection rather than the wait running
	/// out.</returns>
	/// <exception cref="PrinterUnreachableException">The printer couldn't be reached, or kept refusing the connection,
	/// so nothing was sent.</exception>
	/// <exception cref="PrintException">The printer stopped taking data, or the connection failed once it was
	/// open.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	public async Task<AppSocketSendResult> SendAsync(AppSocketAddress address, Stream content, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(address);
		ArgumentNullException.ThrowIfNull(content);

		byte[] buffer = ArrayPool<byte>.Shared.Rent(AppSocketTransport.BufferSize);
		Stream? connection = null;
		bool isAborted = true;
		long sent = 0;

		try
		{
			// The first part is read before connecting, so it can be sent again on a new connection if the printer
			// resets the first before taking it
			int length = await content.ReadAsync(buffer.AsMemory(0, AppSocketTransport.BufferSize), cancellationToken).ConfigureAwait(false);

			connection = await this.ConnectAndSendFirstAsync(address, buffer.AsMemory(0, length), cancellationToken).ConfigureAwait(false);
			sent = length;

			while ((length = await content.ReadAsync(buffer.AsMemory(0, AppSocketTransport.BufferSize), cancellationToken).ConfigureAwait(false)) > 0)
			{
				await this.WriteAsync(address, connection, buffer.AsMemory(0, length), sent, cancellationToken).ConfigureAwait(false);
				sent += length;
			}

			bool closedByPrinter = await this.CloseAsync(address, connection, sent, cancellationToken).ConfigureAwait(false);
			isAborted = false;

			return new AppSocketSendResult(sent, closedByPrinter);
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(buffer);

			if (connection is not null)
			{
				if (isAborted)
				{
					AppSocketTransport.Reset(connection);
				}

				await connection.DisposeAsync().ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// Opens a connection to a printer and closes it again without sending anything, to see whether it answers.
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>Whether the printer took the connection; false if it refused it, as one busy with another computer
	/// does.</returns>
	/// <exception cref="PrinterUnreachableException">The printer couldn't be reached, or didn't answer.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	public async Task<bool> ProbeAsync(AppSocketAddress address, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(address);

		Stream connection;

		try
		{
			connection = await this.ConnectOnceAsync(address, cancellationToken).ConfigureAwait(false);
		}
		catch (SocketException exception) when (exception.SocketErrorCode == SocketError.ConnectionRefused)
		{
			return false;
		}
		catch (SocketException exception)
		{
			throw AppSocketTransport.CreateConnectFailure(address, exception);
		}

		await connection.DisposeAsync().ConfigureAwait(false);

		return true;
	}

	/// <summary>
	/// Resets a connection rather than closing it, so the printer gets nothing more of a job that is stopped.
	/// </summary>
	/// <param name="connection">The connection.</param>
	private static void Reset(Stream connection)
	{
		if (connection is NetworkStream network)
		{
			try
			{
				network.Socket.LingerState = new LingerOption(enable: true, seconds: 0);
			}
			catch (SocketException)
			{
				// Already broken: disposing it is all that's left
			}
			catch (ObjectDisposedException)
			{
				// Already closed
			}
		}
	}

	/// <summary>
	/// Gets whether a connection failure is a printer turning the connection away, which is tried again: refused, or
	/// reset or closed before it took anything.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsTurnedAway(Exception exception)
	{
		SocketException? socketException = exception as SocketException ?? exception.InnerException as SocketException;

		return socketException?.SocketErrorCode is SocketError.ConnectionRefused
												or SocketError.ConnectionReset
												or SocketError.ConnectionAborted
												or SocketError.Shutdown;
	}

	/// <summary>
	/// Makes the exception for a connection that couldn't be opened, so nothing was sent (ADR 0088).
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="exception">Why.</param>
	/// <returns>The exception.</returns>
	private static PrinterUnreachableException CreateConnectFailure(AppSocketAddress address, SocketException exception)
	{
		string message = exception.SocketErrorCode == SocketError.ConnectionRefused
						? ExceptionMessages.FormatConnectionRefused(address.DisplayName, address.Port)
						: ExceptionMessages.FormatConnectFailed(address.DisplayName, exception.Message);

		return new PrinterUnreachableException(message, exception) { NativeErrorCode = exception.ErrorCode };
	}

	/// <summary>
	/// Formats a time in whole seconds, for messages.
	/// </summary>
	/// <param name="time">The time.</param>
	/// <returns>The seconds.</returns>
	private static string ToSeconds(TimeSpan time)
	{
		return Math.Round(time.TotalSeconds, 1).ToString(CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// Opens a connection and sends the first part of the job, trying again while the printer turns the connection
	/// away, for up to the busy retry duration.
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="first">The first part of the job; may be empty.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The connection, with the first part sent.</returns>
	/// <exception cref="PrinterUnreachableException">The printer couldn't be reached, or kept refusing the
	/// connection.</exception>
	/// <exception cref="PrintException">The connection opened, then failed before the printer took any of the
	/// job.</exception>
	private async Task<Stream> ConnectAndSendFirstAsync(AppSocketAddress address, ReadOnlyMemory<byte> first, CancellationToken cancellationToken)
	{
		long started = this.context.TimeProvider.GetTimestamp();
		TimeSpan retryFor = this.context.BusyRetryDuration;

		while (true)
		{
			Stream? connection = null;

			try
			{
				connection = await this.ConnectOnceAsync(address, cancellationToken).ConfigureAwait(false);

				if (!first.IsEmpty)
				{
					await this.WriteAsync(address, connection, first, sent: 0, cancellationToken).ConfigureAwait(false);
				}

				return connection;
			}
			catch (Exception exception) when (AppSocketTransport.IsTurnedAway(exception)
											&& this.context.TimeProvider.GetElapsedTime(started) + this.context.RetryInterval < retryFor)
			{
				if (connection is not null)
				{
					await connection.DisposeAsync().ConfigureAwait(false);
				}

				AppSocketLog.ConnectionRetried(this.context.Logger, address.Id, this.context.RetryInterval, exception);
				await Task.Delay(this.context.RetryInterval, this.context.TimeProvider, cancellationToken).ConfigureAwait(false);
			}
			catch (SocketException exception) when (connection is null)
			{
				// No connection opened, so nothing was sent
				throw AppSocketTransport.CreateConnectFailure(address, exception);
			}
			catch (SocketException exception)
			{
				// The connection opened, then failed before the printer took any of the job: some may have reached it
				await connection!.DisposeAsync().ConfigureAwait(false);

				string message = ExceptionMessages.FormatSendFailed(address.DisplayName, "0", exception.Message);

				throw new PrintException(message, exception) { NativeErrorCode = exception.ErrorCode };
			}
			catch (IOException exception)
			{
				// Turned away for longer than the retries allow, or failed another way, before any of the job was taken
				if (connection is not null)
				{
					await connection.DisposeAsync().ConfigureAwait(false);
				}

				string message = ExceptionMessages.FormatSendFailed(address.DisplayName, "0", exception.Message);

				throw new PrintException(message, exception);
			}
			catch
			{
				if (connection is not null)
				{
					AppSocketTransport.Reset(connection);
					await connection.DisposeAsync().ConfigureAwait(false);
				}

				throw;
			}
		}
	}

	/// <summary>
	/// Opens one connection to a printer, within the connect timeout.
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The connection.</returns>
	/// <exception cref="SocketException">The connection failed.</exception>
	/// <exception cref="PrinterUnreachableException">The printer didn't answer within the connect timeout.</exception>
	private async Task<Stream> ConnectOnceAsync(AppSocketAddress address, CancellationToken cancellationToken)
	{
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(this.context.ConnectTimeout);

		try
		{
			return await this.context.Connector.ConnectAsync(address.EndPoint, timeout.Token).ConfigureAwait(false);
		}
		catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			// No connection opened, so nothing was sent (ADR 0088)
			string message = ExceptionMessages.FormatConnectTimedOut(address.DisplayName, AppSocketTransport.ToSeconds(this.context.ConnectTimeout));

			throw new PrinterUnreachableException(message, exception);
		}
	}

	/// <summary>
	/// Writes part of a job, failing if the printer takes none of it for the stall timeout.
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="connection">The connection.</param>
	/// <param name="data">The part to write.</param>
	/// <param name="sent">How many bytes were sent before it, for messages.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once the part is written.</returns>
	/// <exception cref="PrintException">The printer stopped taking data.</exception>
	/// <exception cref="IOException">The connection failed; the caller decides whether it is tried again.</exception>
	private async Task WriteAsync(AppSocketAddress address, Stream connection, ReadOnlyMemory<byte> data, long sent, CancellationToken cancellationToken)
	{
		using CancellationTokenSource stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		stall.CancelAfter(this.context.UploadStallTimeout);

		try
		{
			await connection.WriteAsync(data, stall.Token).ConfigureAwait(false);
		}
		catch (Exception exception) when (stall.IsCancellationRequested && exception is OperationCanceledException or IOException or SocketException)
		{
			// Cancelling a write can end it with any of these; which token was cancelled says why
			cancellationToken.ThrowIfCancellationRequested();

			string message = ExceptionMessages.FormatSendStalled
			(
				address.DisplayName,
				AppSocketTransport.ToSeconds(this.context.UploadStallTimeout),
				sent.ToString(CultureInfo.CurrentCulture)
			);

			throw new PrintException(message, exception);
		}
		catch (Exception exception) when (sent > 0 && exception is IOException or SocketException)
		{
			string message = ExceptionMessages.FormatSendFailed(address.DisplayName, sent.ToString(CultureInfo.CurrentCulture), exception.Message);

			throw new PrintException(message, exception);
		}
	}

	/// <summary>
	/// Ends a job's connection: shuts down sending, then drops what the printer sends until it closes the connection
	/// or the close timeout runs out.
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="connection">The connection.</param>
	/// <param name="sent">How many bytes were sent, for messages.</param>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>Whether the printer closed the connection, rather than the wait running out.</returns>
	/// <exception cref="PrintException">The printer reset the connection, so it may have lost the end of the job.</exception>
	private async Task<bool> CloseAsync(AppSocketAddress address, Stream connection, long sent, CancellationToken cancellationToken)
	{
		using CancellationTokenSource wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		byte[] discard = ArrayPool<byte>.Shared.Rent(1024);

		try
		{
			if (connection is NetworkStream network)
			{
				network.Socket.Shutdown(SocketShutdown.Send);
			}

			wait.CancelAfter(this.context.CloseTimeout);

			while (await connection.ReadAsync(discard, wait.Token).ConfigureAwait(false) > 0)
			{
				// Status the printer sends unasked, as some ESC/POS printers do, is dropped
			}

			return true;
		}
		catch (Exception exception) when (exception is OperationCanceledException or IOException or SocketException
										&& wait.IsCancellationRequested
										&& !cancellationToken.IsCancellationRequested)
		{
			// The wait ran out, which printers that never close the connection make it do. Cancelling a read can end
			// it with any of these, so which token was cancelled says why
			return false;
		}
		catch (Exception exception) when (exception is IOException or SocketException && !cancellationToken.IsCancellationRequested)
		{
			string message = ExceptionMessages.FormatResetAfterSending(address.DisplayName, sent.ToString(CultureInfo.CurrentCulture), exception.Message);

			throw new PrintException(message, exception);
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(discard);
		}
	}
}
