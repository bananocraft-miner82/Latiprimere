using Xunit;

namespace Latiprimere.Common.Tests.Http;

public sealed class TcpHttpHandlerTests
{
	[Fact]
	public void GivenAConnectTimeoutWhenHandlerCreatedThenItHasItAndFollowsNoRedirect()
	{
		// Arrange
		TimeSpan connectTimeout = TimeSpan.FromSeconds(7);

		// Act
		using SocketsHttpHandler handler = TcpHttpHandler.Create(connectTimeout, (_, _, _, _) => false);

		// Assert
		Assert.Equal(connectTimeout, handler.ConnectTimeout);
		Assert.False(handler.AllowAutoRedirect);
		Assert.NotNull(handler.ConnectCallback);
		Assert.NotNull(handler.SslOptions.RemoteCertificateValidationCallback);
	}

	[Fact]
	public void GivenNoCertificateCallbackWhenHandlerCreatedThenTheStandardCheckStays()
	{
		// Arrange (nothing to arrange)

		// Act
		using SocketsHttpHandler handler = TcpHttpHandler.Create(TcpHttpHandler.DefaultConnectTimeout, certificateCallback: null);

		// Assert
		Assert.Null(handler.SslOptions.RemoteCertificateValidationCallback);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	[InlineData(2147483648)]
	public void GivenAConnectTimeoutTheHandlerCantTakeWhenCreatedThenThrows(double milliseconds)
	{
		// Arrange
		TimeSpan connectTimeout = TimeSpan.FromMilliseconds(milliseconds);

		// Act
		Action create = () => TcpHttpHandler.Create(connectTimeout, certificateCallback: null).Dispose();

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal("connectTimeout", exception.ParamName);
	}
}
