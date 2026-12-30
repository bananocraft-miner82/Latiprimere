using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Resources;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices;

public sealed class TextOptionTests
{
	[Theory]
	[InlineData("", false)]
	[InlineData("1234", false)]
	[InlineData("12345", true)]
	[InlineData("ééé", true)]
	public void GivenAPinWhenTypedThenItsLengthIsCountedAsPrintersDo(string typed, bool isProblem)
	{
		// Arrange — what was typed for a printer that takes 4 bytes, and whether it is too long. An é is two
		TextOption pin = new TextOption(PrintOptionKinds.ReleasePin, OptionPlacement.Offered, 4, null);

		// Act
		pin.Text = typed;

		// Assert
		Assert.Equal(isProblem ? DialogStrings.FormatProblemTextTooLong(DialogStrings.OptionReleasePin, 4) : null, pin.FindProblem());
	}

	[Fact]
	public void GivenATabWhenPastedThenItIsAProblem()
	{
		// Arrange
		TextOption account = new TextOption(PrintOptionKinds.AccountId, OptionPlacement.Offered, 255, null);

		// Act
		account.Text = "Sales\t4";

		// Assert
		Assert.Equal(DialogStrings.FormatProblemTextCharacter(DialogStrings.OptionAccountId), account.FindProblem());
	}
}
