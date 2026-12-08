using System.Net;
using System.Net.Sockets;

namespace Latiprimere.Testing.Fakes;

/// <summary>
/// A scripted AppSocket printer: a TCP listener on the loopback address that records what each connection sends,
/// and can behave as real printers do: closing when the job ends or never, resetting the connection, stopping
/// reading, and sending status unasked (ADR 0073, D9).
/// </summary>
/// <remarks>
/// It serves one connection at a time, as many printers do: another waits in the listener's backlog until the first
/// ends.
/// </remarks>
public sealed class FakeSocketPrinter : IAsyncDisposable
{
	private readonly TcpListener listener;                                       // Takes connections
	private readonly CancellationTokenSource stopping = new CancellationTokenSource(); // Stops the accept loop
	private readonly Lock gate = new Lock();                                     // Guards the connection list
	private readonly List<FakeSocketConnection> connections = new List<FakeSocketConnection>(); // Every connection
	private readonly Task acceptLoop;                                            // Serves connections
	private volatile bool isReadingPaused;                                       // Whether reading is held back

	/// <summary>
	/// Initialises a new instance of the <see cref="FakeSocketPrinter"/> class, listening.
	/// </summary>
	/// <param name="options">How it behaves.</param>
	/// <param name="port">The port to listen on, or 0 for any free one.</param>
	private FakeSocketPrinter(FakeSocketPrinterOptions options, int port)
	{
		this.Options = options;
		this.isReadingPaused = options.PauseReading;
		this.listener = new TcpListener(IPAddress.Loopback, port);
		this.listener.Start();
		this.Port = ((IPEndPoint)this.listener.LocalEndpoint).Port;
		this.acceptLoop = Task.Run(this.AcceptAsync);
	}

	/// <summary>Gets how it behaves.</summary>
	public FakeSocketPrinterOptions Options { get; }

	/// <summary>Gets the port it listens on.</summary>
	public int Port { get; }

	/// <summary>Gets its address, such as <c>socket://127.0.0.1:50123</c>, which is also its printer identifier.</summary>
	public Uri Address
	{
		get
		{
			return new Uri($"socket://127.0.0.1:{this.Port}");
		}
	}

	/// <summary>Gets its printer identifier.</summary>
	public string PrinterId
	{
		get
		{
			return this.Address.OriginalString;
		}
	}

	/// <summary>Gets every connection so far, in the order they were taken, empty ones included.</summary>
	public IReadOnlyList<FakeSocketConnection> Connections
	{
		get
		{
			lock (this.gate)
			{
				return this.connections.ToList();
			}
		}
	}

	/// <summary>
	/// Gets or sets a value indicating whether reading is held back, so a job being sent stalls once the network's
	/// buffers are full.
	/// </summary>
	public bool IsReadingPaused
	{
		get
		{
			return this.isReadingPaused;
		}
		set
		{
			this.isReadingPaused = value;
		}
	}

	/// <summary>
	/// Starts a printer listening on the loopback address.
	/// </summary>
	/// <param name="options">How it behaves, or <see langword="null"/> for a printer that reads every job and closes
	/// the connection.</param>
	/// <param name="port">The port, or 0 for any free one.</param>
	/// <returns>The printer.</returns>
	public static FakeSocketPrinter Start(FakeSocketPrinterOptions? options = null, int port = 0)
	{
		return new FakeSocketPrinter(options ?? new FakeSocketPrinterOptions(), port);
	}

	/// <summary>
	/// Finds a port nothing listens on, so a connection to it is refused.
	/// </summary>
	/// <returns>The port.</returns>
	public static int FindFreePort()
	{
		TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
		probe.Start();
		int port = ((IPEndPoint)probe.LocalEndpoint).Port;
		probe.Stop();

		return port;
	}

	/// <summary>
	/// Waits until a number of connections have ended, so what they sent is complete.
	/// </summary>
	/// <param name="count">How many.</param>
	/// <param name="timeout">The longest wait.</param>
	/// <returns>The connections, in order.</returns>
	/// <exception cref="TimeoutException">Fewer had ended in time.</exception>
	public async Task<IReadOnlyList<FakeSocketConnection>> WaitForEndedConnectionsAsync(int count, TimeSpan timeout)
	{
		DateTime giveUpAt = DateTime.UtcNow + timeout;

		while (true)
		{
			List<FakeSocketConnection> ended = this.Connections.Where(connection => connection.HasEnded).ToList();

			if (ended.Count >= count)
			{
				return ended;
			}

			if (DateTime.UtcNow > giveUpAt)
			{
				throw new TimeoutException($"{ended.Count} of {count} connections had ended after {timeout}.");
			}

			await Task.Delay(20).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Stops listening and drops any connection still open.
	/// </summary>
	/// <returns>A task that completes once it has stopped.</returns>
	public async ValueTask DisposeAsync()
	{
		await this.stopping.CancelAsync().ConfigureAwait(false);
		this.listener.Stop();

		try
		{
			await this.acceptLoop.ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			// Stopped
		}

		this.listener.Dispose();
		this.stopping.Dispose();
	}

	/// <summary>
	/// Takes connections one at a time, until stopped.
	/// </summary>
	/// <returns>A task that completes when stopped.</returns>
	private async Task AcceptAsync()
	{
		while (!this.stopping.IsCancellationRequested)
		{
			Socket socket;

			try
			{
				socket = await this.listener.AcceptSocketAsync(this.stopping.Token).ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
			{
				return;
			}

			FakeSocketConnection connection = new FakeSocketConnection();

			lock (this.gate)
			{
				this.connections.Add(connection);
			}

			using (socket)
			{
				await this.ServeAsync(socket, connection).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// Serves one connection as the options say.
	/// </summary>
	/// <param name="socket">The connection.</param>
	/// <param name="connection">Where to record what it sends.</param>
	/// <returns>A task that completes when the connection has ended.</returns>
	private async Task ServeAsync(Socket socket, FakeSocketConnection connection)
	{
		CancellationToken stop = this.stopping.Token;

		try
		{
			socket.ReceiveBufferSize = this.Options.ReceiveBufferSize;

			if (this.Options.Greeting is { Length: > 0 } greeting)
			{
				await socket.SendAsync(greeting, SocketFlags.None, stop).ConfigureAwait(false);
			}

			byte[] buffer = new byte[4096];
			bool sawEnd = false;

			while (true)
			{
				while (this.isReadingPaused)
				{
					await Task.Delay(20, stop).ConfigureAwait(false);
				}

				int read = await socket.ReceiveAsync(buffer, SocketFlags.None, stop).ConfigureAwait(false);

				if (read == 0)
				{
					sawEnd = true;

					break;
				}

				connection.Append(buffer.AsSpan(0, read));
			}

			switch (this.Options.Close)
			{
				case FakeSocketClose.Reset:
					socket.LingerState = new LingerOption(true, 0);
					break;

				case FakeSocketClose.Never:
					// Keep the connection open until the client gives up on it. A connection the client has only shut
					// down for sending can't be told from one it has closed but by sending, so a status byte goes every
					// so often, as printers that send status do, until sending fails
					try
					{
						while (true)
						{
							await Task.Delay(50, stop).ConfigureAwait(false);
							await socket.SendAsync(new byte[] { 0 }, SocketFlags.None, stop).ConfigureAwait(false);
						}
					}
					catch (SocketException)
					{
						// The client closed it
					}

					break;

				default:
					socket.Shutdown(SocketShutdown.Both);
					break;
			}

			connection.End(wasReset: false, sawEnd);
		}
		catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
		{
			// The client reset the connection, or the printer is stopping
			connection.End(wasReset: exception is SocketException, sawEnd: false);
		}
	}
}
