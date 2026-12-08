using Xunit;

namespace Latiprimere.AppSocket.Tests;

public sealed class AppSocketOptionsTests
{
	[Fact]
	public void GivenNewOptionsWhenReadThenTheDefaultsAreTheDocumentedOnes()
	{
		// Arrange
		AppSocketOptions options = new AppSocketOptions();

		// Act — the defaults are read below

		// Assert
		Assert.Empty(options.Printers);
		Assert.Null(options.DefaultPrinterAddress);
		Assert.False(options.AllowAnyPrinterAddress);
		Assert.Equal(TimeSpan.FromSeconds(10), options.ConnectTimeout);
		Assert.Equal(TimeSpan.FromMinutes(2), options.BusyRetryDuration);
		Assert.Equal(TimeSpan.FromMinutes(5), options.UploadStallTimeout);
		Assert.Equal(TimeSpan.FromSeconds(10), options.CloseTimeout);
		Assert.True(options.CheckConnectionForStatus);
		Assert.Equal(9100, AppSocketOptions.DefaultPort);
	}

	[Fact]
	public void GivenZeroOrNegativeTimesWhenSetThenTheOnesThatMustBePositiveAreRefused()
	{
		// Arrange
		AppSocketOptions options = new AppSocketOptions();

		// Act and assert
		Assert.Throws<ArgumentOutOfRangeException>(() => options.ConnectTimeout = TimeSpan.Zero);
		Assert.Throws<ArgumentOutOfRangeException>(() => options.UploadStallTimeout = TimeSpan.Zero);
		Assert.Throws<ArgumentOutOfRangeException>(() => options.BusyRetryDuration = TimeSpan.FromSeconds(-1));
		Assert.Throws<ArgumentOutOfRangeException>(() => options.CloseTimeout = TimeSpan.FromSeconds(-1));
		Assert.Throws<ArgumentOutOfRangeException>(() => options.ConnectTimeout = TimeSpan.FromDays(30));
	}

	[Fact]
	public void GivenAnInfiniteStallTimeoutWhenSetThenItIsTakenAsNoLimit()
	{
		// Arrange
		AppSocketOptions options = new AppSocketOptions();

		// Act
		options.UploadStallTimeout = Timeout.InfiniteTimeSpan;

		// Assert
		Assert.Equal(Timeout.InfiniteTimeSpan, options.UploadStallTimeout);
		Assert.Throws<ArgumentOutOfRangeException>(() => options.UploadStallTimeout = TimeSpan.FromSeconds(-2));
		Assert.Throws<ArgumentOutOfRangeException>(() => options.ConnectTimeout = Timeout.InfiniteTimeSpan);
	}

	[Fact]
	public void GivenZeroWhenSetAsTheBusyRetryOrCloseTimeThenItIsTaken()
	{
		// Arrange
		AppSocketOptions options = new AppSocketOptions();

		// Act
		options.BusyRetryDuration = TimeSpan.Zero;
		options.CloseTimeout = TimeSpan.Zero;

		// Assert
		Assert.Equal(TimeSpan.Zero, options.BusyRetryDuration);
		Assert.Equal(TimeSpan.Zero, options.CloseTimeout);
	}
}
