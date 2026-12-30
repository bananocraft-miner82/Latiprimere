using System.Net;
using System.Net.Sockets;

namespace Latiprimere.Testing.Fakes;

/// <summary>
/// A scripted AppSocket printer: a TCP listener on the loopback address that records what each connection sends,
/// and can behave as real printers do: closing when the job ends or never, resetting the connection, stopping
/// reading, and sending status unasked (ADR 0073, D9).
/// </summary>
/// <remarks>
/// <para>
/// It serves one connection at a time, as many printers do: another waits in the listener's backlog until the first
/// ends.
/// </para>
/// <para>
/// One made with <see cref="StartRefusing"/> holds its port without listening, so the system refuses every connection,
/// as a printer busy with another computer does, until <see cref="AcceptFromNow"/>. The port is never free between
/// the two, so nothing else can take it.
/// </para>
/// <para>
/// macOS doesn't refuse a connection to a port held without listening: it drops it unanswered, as the BSDs do, so the
/// connection times out. There the port is let go while it refuses, and taken again by <see cref="AcceptFromNow"/>.
/// Another program could take it in between, but the tests would then fail rather than pass.
/// </para>
/// </remarks>
public sealed class FakeSocketPrinter : IAsyncDisposable
{
	private static readonly bool CanHoldPortWhileRefusing = !OperatingSystem.IsMacOS(); // Whether a held port is refused
	private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(200); // How long nothing comes before it checks

	private readonly CancellationTokenSource stopping = new CancellationTokenSource(); // Stops the accept loop
	private readonly Lock gate = new Lock();                                     // Guards the connection list and the loop
	private readonly List<FakeSocketConnection> connections = new List<FakeSocketConnection>(); // Every connection
	private Socket? listener;                                                    // Holds the port, and takes connections
	private Task? acceptLoop;                                                    // Serves connections, once accepting
	private volatile bool isReadingPaused;                                       // Whether reading is held back
	private bool isDisposed;                                                     // Whether it has stopped

	/// <summary>
	/// Initialises a new instance of the <see cref="FakeSocketPrinter"/> class, holding a free port on the loopback
	/// address.
	/// </summary>
	/// <param name="options">How it behaves.</param>
	/// <param name="accept">Whether to take connections from the start, rather than refuse them until
	/// <see cref="AcceptFromNow"/>.</param>
	private FakeSocketPrinter(FakeSocketPrinterOptions options, bool accept)
	{
		this.Options = options;
		this.isReadingPaused = options.PauseReading;
		this.listener = FakeSocketPrinter.Bind(0);
		this.Port = ((IPEndPoint)this.listener.LocalEndPoint!).Port;

		if (accept)
		{
			this.AcceptFromNow();
		}
		else if (!FakeSocketPrinter.CanHoldPortWhileRefusing)
		{
			// Only a port nothing holds is refused here
			this.listener.Dispose();
			this.listener = null;
		}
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
	/// Starts a printer listening on a free port on the loopback address.
	/// </summary>
	/// <param name="options">How it behaves, or <see langword="null"/> for a printer that reads every job and closes
	/// the connection.</param>
	/// <returns>The printer.</returns>
	public static FakeSocketPrinter Start(FakeSocketPrinterOptions? options = null)
	{
		return new FakeSocketPrinter(options ?? new FakeSocketPrinterOptions(), accept: true);
	}

	/// <summary>
	/// Starts a printer that refuses every connection, as one busy with another computer does, until
	/// <see cref="AcceptFromNow"/>; one never told to accept stands for an address where nothing listens.
	/// </summary>
	/// <param name="options">How it behaves once it accepts, or <see langword="null"/> for a printer that reads every
	/// job and closes the connection.</param>
	/// <returns>The printer.</returns>
	public static FakeSocketPrinter StartRefusing(FakeSocketPrinterOptions? options = null)
	{
		return new FakeSocketPrinter(options ?? new FakeSocketPrinterOptions(), accept: false);
	}

	/// <summary>
	/// Starts taking connections, on the port it has held since it started.
	/// </summary>
	/// <exception cref="InvalidOperationException">It already takes connections.</exception>
	/// <exception cref="ObjectDisposedException">It has stopped.</exception>
	/// <exception cref="SocketException">On macOS, another program took the port while it refused.</exception>
	public void AcceptFromNow()
	{
		lock (this.gate)
		{
			ObjectDisposedException.ThrowIf(this.isDisposed, this);

			if (this.acceptLoop is not null)
			{
				throw new InvalidOperationException("The printer already takes connections.");
			}

			Socket socket = this.listener ??= FakeSocketPrinter.Bind(this.Port);
			socket.Listen();
			this.acceptLoop = Task.Run(() => this.AcceptAsync(socket));
		}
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
		Task? loop;
		Socket? socket;

		lock (this.gate)
		{
			if (this.isDisposed)
			{
				return;
			}

			this.isDisposed = true;
			loop = this.acceptLoop;
			socket = this.listener;
		}

		await this.stopping.CancelAsync().ConfigureAwait(false);
		socket?.Dispose();

		if (loop is not null)
		{
			try
			{
				await loop.ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
				// Stopped
			}
		}

		this.stopping.Dispose();
	}

	/// <summary>
	/// Makes a socket holding a port on the loopback address, not yet listening.
	/// </summary>
	/// <param name="port">The port, or 0 for any free one.</param>
	/// <returns>The socket.</returns>
	private static Socket Bind(int port)
	{
		Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

		try
		{
			// Bound but not listening, the port is this printer's, and every connection to it is refused but on macOS
			socket.Bind(new IPEndPoint(IPAddress.Loopback, port));

			return socket;
		}
		catch
		{
			socket.Dispose();

			throw;
		}
	}

	/// <summary>
	/// Takes connections one at a time, until stopped.
	/// </summary>
	/// <param name="listener">The listening socket.</param>
	/// <returns>A task that completes when stopped.</returns>
	private async Task AcceptAsync(Socket listener)
	{
		while (!this.stopping.IsCancellationRequested)
		{
			Socket socket;

			try
			{
				socket = await listener.AcceptAsync(this.stopping.Token).ConfigureAwait(false);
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

				int read = await this.ReceiveAsync(socket, buffer, stop).ConfigureAwait(false);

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

	/// <summary>
	/// Receives the next part of what a connection sends.
	/// </summary>
	/// <remarks>
	/// A client's reset can go unseen when it comes while reading is held back and the buffers are full. The connection
	/// then only looks quiet, and would be waited on for ever. So one whose reading was held back is sent a status byte
	/// whenever it is quiet, as printers that send status do: a client that has gone answers it with another reset, and
	/// one that hasn't ignores it. Others aren't sent any, as they get only what their test says.
	/// </remarks>
	/// <param name="socket">The connection.</param>
	/// <param name="buffer">Where to put it.</param>
	/// <param name="stop">Cancelled when the printer stops.</param>
	/// <returns>How many bytes came; 0 once the client has sent everything.</returns>
	/// <exception cref="SocketException">The client reset the connection.</exception>
	private async Task<int> ReceiveAsync(Socket socket, byte[] buffer, CancellationToken stop)
	{
		Task<int> receiving = socket.ReceiveAsync(buffer, SocketFlags.None, stop).AsTask();

		while (this.Options.PauseReading && await Task.WhenAny(receiving, Task.Delay(FakeSocketPrinter.QuietTime, stop)).ConfigureAwait(false) != receiving)
		{
			await socket.SendAsync(new byte[] { 0 }, SocketFlags.None, stop).ConfigureAwait(false);
		}

		return await receiving.ConfigureAwait(false);
	}
}
