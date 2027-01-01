using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Scans;

/// <summary>
/// <see cref="ScanFailure"/>: every failure in plain words.
/// </summary>
public sealed class ScanFailureTests
{
	[Theory]
	[InlineData(ScanFailureReason.ScannerBusy, "The scanner is busy.", "Wait until")]
	[InlineData(ScanFailureReason.FeederEmpty, "There is no paper in the feeder.", "Put paper in it")]
	[InlineData(ScanFailureReason.FeederJam, "Paper is stuck in the feeder.", "Take it out")]
	[InlineData(ScanFailureReason.ScannerStopped, "The scanner has stopped, and needs attention.", "Its own screen")]
	[InlineData(ScanFailureReason.Canceled, "The scan was cancelled at the scanner.", null)]
	[InlineData(ScanFailureReason.Unknown, "Scanning failed.", "From the scanner.")]
	public void GivenAReasonWhenDescribedThenItSaysWhatToDo(ScanFailureReason reason, string title, string? detail)
	{
		// Act
		DialogMessage message = ScanFailure.Describe(new ScanException("From the scanner.") { Reason = reason });

		// Assert
		Assert.Equal(title, message.Title);

		if (detail is null)
		{
			Assert.Null(message.Detail);
		}
		else
		{
			Assert.StartsWith(detail, message.Detail, StringComparison.Ordinal);
		}
	}

	[Fact]
	public void GivenOtherFailuresWhenDescribedThenEachHasItsOwnTitle()
	{
		// Arrange
		Exception[] failures =
		[
			new ScanCertificateException("x"), new ScanAuthenticationException("x"), new ScannerNotFoundException("x"),
			new ScannerUnreachableException("x"), new ScanSystemUnavailableException("x"), new NotSupportedException("x"),
			new InvalidOperationException("x")
		];

		// Act
		DialogMessage[] messages = [.. failures.Select(ScanFailure.Describe)];

		// Assert
		Assert.Equal
		(
			[
				"The scanner's certificate isn't trusted.", "The scanner needs a sign-in, or refused the one it was given.",
				"The scanner isn't there any more.", "The scanner can't be reached.", "Scanning isn't available on this computer now.",
				"This scanner can't scan as it is set.", "Scanning failed."
			],
			messages.Select(message => message.Title)
		);

		Assert.All(messages, message => Assert.Equal("x", message.Detail));
	}
}
