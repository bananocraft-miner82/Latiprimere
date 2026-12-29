using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Resources;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices;

public sealed class NumberOptionTests
{
	[Theory]
	[InlineData("1", 1)]
	[InlineData("99", 99)]
	[InlineData("0", null)]
	[InlineData("100", null)]
	[InlineData("1.5", null)]
	[InlineData("79228162514264337593543950335", null)]
	[InlineData(null, null)]
	public void GivenCopiesWhenTypedThenOnlyAWholeNumberInsideTheLimitsIsUsed(string? typed, int? expected)
	{
		// Arrange — what was typed, and the number used, null when there is a problem
		NumberOption copies = new NumberOption(PrintOptionKinds.Copies, OptionPlacement.Offered, (1, 99), null, unset: 1);

		// Act
		copies.Number = typed is null ? null : decimal.Parse(typed, System.Globalization.CultureInfo.InvariantCulture);

		// Assert
		Assert.Equal(expected, copies.Whole);
		Assert.Equal
		(
			expected is null ? DialogStrings.FormatProblemWholeNumber(DialogStrings.OptionCopies, 1L, 99L) : null,
			copies.FindProblem()
		);
	}

	[Fact]
	public void GivenAPriorityWhenLeftEmptyThenItIsThePrintersDefault()
	{
		// Arrange
		NumberOption priority = new NumberOption(PrintOptionKinds.Priority, OptionPlacement.Offered, (1, 100), 50);

		// Act
		priority.Number = null;

		// Assert
		Assert.Null(priority.FindProblem());
		Assert.False(priority.IsSet);
		Assert.Null(priority.Whole);
	}
}
