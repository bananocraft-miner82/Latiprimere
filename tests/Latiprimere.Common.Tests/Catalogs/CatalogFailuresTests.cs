using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using Xunit;

namespace Latiprimere.Common.Tests.Catalogs;

public sealed class CatalogFailuresTests
{
	/// <summary>Gives exceptions, and whether a catalog goes on without the system that threw them.</summary>
	/// <returns>The exceptions.</returns>
	public static TheoryData<Exception, bool> Exceptions()
	{
		return new TheoryData<Exception, bool>
		{
			{ new SocketException(), true },
			{ new IOException(), true },
			{ new HttpRequestException(), true },
			{ new TimeoutException(), true },
			{ new UnauthorizedAccessException(), true },
			{ new Win32Exception(5), true },
			{ new OperationCanceledException(), true }, // The caller hasn't cancelled, so it is a timeout
			{ new InvalidOperationException(), false },
			{ new ArgumentException("A bug"), false }
		};
	}

	[Theory]
	[MemberData(nameof(CatalogFailuresTests.Exceptions))]
	public void GivenAnExceptionWhenCheckedThenOnlyTheSurroundingsCount(Exception exception, bool expected)
	{
		// Act
		bool isFailure = CatalogFailures.IsFailureOfSurroundings(exception, CancellationToken.None);

		// Assert
		Assert.Equal(expected, isFailure);
	}

	[Fact]
	public void GivenTheCallersCancellationWhenRecordedThenItIsMarkedAsThatAndNotAsAFailure()
	{
		// Arrange
		using Activity activity = new Activity("test");
		CancellationToken canceled = new CancellationToken(canceled: true);
		OperationCanceledException exception = new OperationCanceledException(canceled);

		// Act
		bool isFailure = CatalogFailures.IsFailureOfSurroundings(exception, canceled);
		CatalogFailures.RecordException(activity, exception, canceled);

		// Assert
		Assert.False(isFailure);
		Assert.Equal(ActivityStatusCode.Unset, activity.Status);
		Assert.Equal(true, activity.GetTagItem("latiprimere.caller_canceled"));
		Assert.Empty(activity.Events);
	}

	[Fact]
	public void GivenAFailureWhenRecordedThenItsTypeIsButNotItsMessage()
	{
		// Arrange
		using Activity activity = new Activity("test");

		// Act
		CatalogFailures.RecordException(activity, new IOException("C:/private/contract.pdf"), CancellationToken.None);

		// Assert
		Assert.Equal(ActivityStatusCode.Error, activity.Status);
		Assert.Null(activity.StatusDescription);
		Assert.Equal("System.IO.IOException", activity.GetTagItem("error.type"));
		ActivityEvent recorded = Assert.Single(activity.Events);
		Assert.Equal([new KeyValuePair<string, object?>("exception.type", "System.IO.IOException")], recorded.Tags);
	}
}
