using Latiprimere.Outbox.Sending;
using Xunit;

namespace Latiprimere.Outbox.Tests.Sending;

public sealed class OutboxRetriesTests
{
	private const string AddressId = "ipp:ipp://192.0.2.10/ipp/print";   // A printer by its address
	private const string DnsSdId = "ipp:dnssd:Office Laser";             // A printer by the name it announces

	public static TheoryData<string, Exception> Retried { get; } = new TheoryData<string, Exception>
	{
		{ "unreachable", new PrinterUnreachableException("Off.") },
		{ "no access token to be had", new PrintAuthenticationException("The sign-in service is down.") { IsCredentialUnavailable = true } },
		{ "unreachable, a subtype's inner", new PrinterUnreachableException("Off.", new TimeoutException()) },
		{ "busy", new PrintException("Busy.") { NativeErrorCode = OutboxRetries.Busy } },
		{ "not accepting jobs", new PrintException("Paused.") { NativeErrorCode = OutboxRetries.NotAcceptingJobs } }
	};

	public static TheoryData<string, Exception> Failed { get; } = new TheoryData<string, Exception>
	{
		{ "refused by the printer", new PrintException("client-error-document-format-not-supported") { NativeErrorCode = 0x040A } },
		{ "lost part way through the upload", new PrintException("The connection was lost.") },
		{ "an access token refused", new PrintAuthenticationException("Refused.") },
		{ "not found by its address", PrinterNotFoundException.FromPrinterId(OutboxRetriesTests.AddressId) },
		{ "a print system not on this computer", new PrintSystemUnavailableException("No CUPS.") },
		{ "several documents not supported", new NotSupportedException("One document a job.") },
		{ "a bad option", new ArgumentException("Copies.") },
		{ "its documents gone", new FileNotFoundException("document-0") },
		{ "a certificate not trusted", new PrintCertificateException("Untrusted.") }
	};

	[Theory]
	[MemberData(nameof(OutboxRetriesTests.Retried))]
	public void GivenAFailureWhereNothingReachedThePrinterWhenCheckedThenItIsRetried(string why, Exception exception)
	{
		// Arrange — the failure provided by MemberData above, its description for the test's name
		_ = why;

		// Act
		bool retried = OutboxRetries.IsWorthRetrying(exception, OutboxRetriesTests.AddressId);

		// Assert
		Assert.True(retried);
	}

	[Theory]
	[MemberData(nameof(OutboxRetriesTests.Failed))]
	public void GivenAnyOtherFailureWhenCheckedThenTheJobFailsAtOnce(string why, Exception exception)
	{
		// Arrange — the failure provided by MemberData above, its description for the test's name
		_ = why;

		// Act
		bool retried = OutboxRetries.IsWorthRetrying(exception, OutboxRetriesTests.AddressId);

		// Assert
		Assert.False(retried);
	}

	[Theory]
	[InlineData("cups:Office", OutboxRetries.Busy, true)]
	[InlineData("cups:Office", OutboxRetries.NotAcceptingJobs, true)]
	[InlineData("windows:Office", OutboxRetries.Busy, false)]
	[InlineData("windows:Office", OutboxRetries.NotAcceptingJobs, false)]
	[InlineData("socket://192.0.2.10:9100", OutboxRetries.Busy, false)]
	[InlineData("custom:Office", OutboxRetries.Busy, false)]
	public void GivenACodeThatMeansBusyInIppWhenCheckedThenOnlyAnIppOrCupsPrinterIsRetried(string printerId, int code, bool expected)
	{
		// Arrange — the printer and code provided by InlineData above: 0x0507 is IPP's server-error-busy, but a
		// Windows queue's 1287 is ERROR_UNIDENTIFIED_ERROR, and other print systems give codes of their own
		PrintException exception = new PrintException("Failed.") { NativeErrorCode = code };

		// Act
		bool retried = OutboxRetries.IsWorthRetrying(exception, printerId);

		// Assert
		Assert.Equal(expected, retried);
	}

	[Fact]
	public void GivenAPrinterNotFoundByItsDnsSdNameWhenCheckedThenItIsRetriedAsItMayBeOff()
	{
		// Arrange
		PrinterNotFoundException exception = PrinterNotFoundException.FromPrinterId(OutboxRetriesTests.DnsSdId);

		// Act
		bool retried = OutboxRetries.IsWorthRetrying(exception, OutboxRetriesTests.DnsSdId);

		// Assert
		Assert.True(retried);
	}

	[Theory]
	[InlineData(1, 30)]
	[InlineData(2, 60)]
	[InlineData(3, 120)]
	[InlineData(4, 240)]
	[InlineData(5, 300)]
	[InlineData(6, 300)]
	[InlineData(500, 300)]
	public void GivenAttemptsSoFarWhenTheWaitIsWorkedOutThenItDoublesUpToFiveMinutes(int attempts, int seconds)
	{
		// Arrange — the attempts and the wait provided by InlineData above, with no jitter
		OutboxSenderSettings settings = new OutboxSenderSettings();

		// Act
		TimeSpan wait = OutboxRetries.GetWait(attempts, settings, random: 1);

		// Assert
		Assert.Equal(TimeSpan.FromSeconds(seconds), wait);
	}

	[Fact]
	public void GivenTheMostJitterWhenTheWaitIsWorkedOutThenItIsAFifthShorter()
	{
		// Arrange
		OutboxSenderSettings settings = new OutboxSenderSettings();

		// Act
		TimeSpan wait = OutboxRetries.GetWait(1, settings, random: 0);

		// Assert
		Assert.Equal(TimeSpan.FromSeconds(24), wait);
	}
}
