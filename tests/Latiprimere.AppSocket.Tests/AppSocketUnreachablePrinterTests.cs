using System.Net;
using System.Net.Sockets;
using Xunit;

namespace Latiprimere.AppSocket.Tests;

/// <summary>
/// Printers that can't be reached, through connections faked below the transport (ADR 0088).
/// </summary>
public sealed class AppSocketUnreachablePrinterTests
{
	[Fact]
	public async Task GivenAPrinterThatNeverAnswersWhenAJobIsSentThenItFailsAsUnreachableOnceTheConnectTimeoutRunsOut()
	{
		// Arrange — the connection is never made, as at an address nothing answers at
		using AppSocketPrintSystem printSystem = AppSocketUnreachablePrinterTests.Create("socket://192.0.2.10:9100", new NeverConnects());
		IPrinter printer = (await printSystem.FindPrinterAsync("socket://192.0.2.10:9100", TestContext.Current.CancellationToken))!;

		// Act
		Func<Task> submit = () => printer.SubmitAsync(TestPrintSystems.Raw([1]), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		PrinterUnreachableException exception = await Assert.ThrowsAsync<PrinterUnreachableException>(submit);
		Assert.Contains("192.0.2.10:9100", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenANameThatDoesNotResolveWhenAJobIsSentThenItFailsAsUnreachable()
	{
		// Arrange
		using AppSocketPrintSystem printSystem = AppSocketUnreachablePrinterTests.Create("socket://label-printer.invalid:9100", new NeverConnects());
		IPrinter printer = (await printSystem.FindPrinterAsync("socket://label-printer.invalid:9100", TestContext.Current.CancellationToken))!;

		// Act
		Func<Task> submit = () => printer.SubmitAsync(TestPrintSystems.Raw([1]), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert — the native code is the system's own, so its number is SocketError's only on Windows
		PrinterUnreachableException exception = await Assert.ThrowsAsync<PrinterUnreachableException>(submit);
		SocketException cause = Assert.IsType<SocketException>(exception.InnerException);
		Assert.Equal(SocketError.HostNotFound, cause.SocketErrorCode);
		Assert.Equal(cause.ErrorCode, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenAPrinterThatResetsAnOpenConnectionBeforeTakingAnythingWhenAJobIsSentThenItIsNotUnreachable()
	{
		// Arrange — a connection opened, so some of the job may have reached the printer
		using AppSocketPrintSystem printSystem = AppSocketUnreachablePrinterTests.Create("socket://192.0.2.10:9100", new ConnectsThenResets());
		IPrinter printer = (await printSystem.FindPrinterAsync("socket://192.0.2.10:9100", TestContext.Current.CancellationToken))!;

		// Act
		Func<Task> submit = () => printer.SubmitAsync(TestPrintSystems.Raw([1]), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert — exactly PrintException
		await Assert.ThrowsAsync<PrintException>(submit);
	}

	/// <summary>
	/// Creates a print system whose connections go through a fake, with no retries and a short connect timeout.
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="tcp">The fake connections.</param>
	/// <returns>The print system.</returns>
	private static AppSocketPrintSystem Create(string address, ITcpConnector tcp)
	{
		AppSocketContext context = new AppSocketContext
		{
			ConnectTimeout           = TimeSpan.FromMilliseconds(200),
			BusyRetryDuration        = TimeSpan.Zero,
			UploadStallTimeout       = TimeSpan.FromSeconds(5),
			CloseTimeout             = TimeSpan.FromSeconds(5),
			CheckConnectionForStatus = true,
			Connector                = new HappyEyeballsConnector(new FailingResolver(), tcp, TimeSpan.FromMilliseconds(250), TimeProvider.System)
		};

		Assert.True(AppSocketAddress.TryParse(new Uri(address), out AppSocketAddress? parsed));

		return new AppSocketPrintSystem(context, [(parsed, new AppSocketPrinterSettings { Address = new Uri(address) })], defaultAddress: null, allowsAnyPrinterAddress: false);
	}

	/// <summary>
	/// A resolver for which no name resolves.
	/// </summary>
	private sealed class FailingResolver : IHostResolver
	{
		/// <inheritdoc/>
		public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
		{
			throw new SocketException((int)SocketError.HostNotFound);
		}
	}

	/// <summary>
	/// Connections that never open, until cancelled.
	/// </summary>
	private sealed class NeverConnects : ITcpConnector
	{
		/// <inheritdoc/>
		public async Task<Stream> ConnectAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
		{
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);

			throw new InvalidOperationException("Never reached.");
		}
	}

	/// <summary>
	/// Connections that open, then are reset at the first write.
	/// </summary>
	private sealed class ConnectsThenResets : ITcpConnector
	{
		/// <inheritdoc/>
		public Task<Stream> ConnectAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
		{
			return Task.FromResult<Stream>(new ResettingStream());
		}
	}

	/// <summary>
	/// A stream reset by the other end as soon as anything is written to it.
	/// </summary>
	private sealed class ResettingStream : MemoryStream
	{
		/// <inheritdoc/>
		public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
		{
			throw new IOException("Reset.", new SocketException((int)SocketError.ConnectionReset));
		}
	}
}
