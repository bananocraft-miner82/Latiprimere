using Xunit;

namespace Latiprimere.Common.Tests.Errors;

public sealed class ErrorTextTests
{
	/// <summary>Gets exceptions about arguments, and one that isn't.</summary>
	public static TheoryData<Exception> Exceptions
	{
		get
		{
			return
			[
				new ArgumentException("No such paper.", "options"),
				new ArgumentOutOfRangeException("options", 7, "No such paper."),
				new ArgumentException("No such paper."),
				new InvalidOperationException("No such paper.")
			];
		}
	}

	[Theory]
	[MemberData(nameof(ErrorTextTests.Exceptions), DisableDiscoveryEnumeration = true)]
	public void GivenAnExceptionWhenDescribedThenOnlyTheReasonIsGiven(Exception exception)
	{
		// Arrange (provided by MemberData above)

		// Act
		string text = ErrorText.Describe(exception);

		// Assert
		Assert.Equal("No such paper.", text);
	}
}
