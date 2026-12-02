using Latiprimere.Demo.Presentation;
using Xunit;

namespace Latiprimere.Demo.Tests.Presentation;

public sealed class StateReasonsTests
{
	[Theory]
	[InlineData("media-empty-error", "Error", "Out of paper")]
	[InlineData("toner-low-warning", "Warning", "Toner is low")]
	[InlineData("offline-report", "Report", "The printer can't be reached")]
	[InlineData("paused", "Information", "The queue is paused")]
	public void GivenACommonReasonWhenDescribedThenGivesItsSeverityAndMeaning(string keyword, string severity, string text)
	{
		// Arrange — keyword is one of the reasons the guide lists, with each suffix

		// Act
		StateReason reason = StateReasons.Describe(keyword);

		// Assert
		Assert.Equal(keyword, reason.Keyword);
		Assert.Equal(Enum.Parse<ReasonSeverity>(severity), reason.Severity);
		Assert.Equal(text, reason.Text);
	}

	[Fact]
	public void GivenAReasonTheDemoDoesNotKnowWhenDescribedThenGivesTheKeyword()
	{
		// Arrange
		const string keyword = "com.example-tray-heater-cold-warning";

		// Act
		StateReason reason = StateReasons.Describe(keyword);

		// Assert
		Assert.Equal(ReasonSeverity.Warning, reason.Severity);
		Assert.Equal(keyword, reason.Text);
	}
}
