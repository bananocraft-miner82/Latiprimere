using Xunit;

namespace Latiprimere.Scanning.Tests;

public sealed class ScanExceptionTests
{
	[Fact]
	public void GivenEachExceptionWhenMadeWithoutAMessageThenItHasOneOfItsOwnAndIsAScanException()
	{
		// Arrange
		ScanException[] exceptions =
		[
			new ScanException(),
			new ScannerNotFoundException(),
			new ScannerUnreachableException(),
			new ScanAuthenticationException(),
			new ScanCertificateException(),
			new ScanSystemUnavailableException()
		];

		// Act
		List<string> messages = exceptions.Select(exception => exception.Message).ToList();

		// Assert
		Assert.Equal(exceptions.Length, messages.Distinct(StringComparer.Ordinal).Count());
		Assert.All(exceptions, exception => Assert.DoesNotContain(exception.GetType().FullName!, exception.Message, StringComparison.Ordinal));
		Assert.All(exceptions, exception => Assert.Equal(ScanFailureReason.Unknown, exception.Reason));
	}
}
