using Latiprimere.Demo.ViewModels.Printing;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printing;

public sealed class VendorOptionEditorViewModelTests
{
	[Fact]
	public void GivenAnOptionLeftAloneWhenReadThenIsNotSet()
	{
		// Arrange
		VendorOptionEditorViewModel editor = new VendorOptionEditorViewModel(VendorOptionEditorViewModelTests.Choice(several: false));

		// Act
		string? value = editor.GetValue();

		// Assert
		Assert.Null(value);
		Assert.True(editor.IsSingleChoice);
	}

	[Fact]
	public void GivenSeveralChoicesTickedWhenReadThenGivesThemSeparatedByCommas()
	{
		// Arrange
		VendorOptionEditorViewModel editor = new VendorOptionEditorViewModel(VendorOptionEditorViewModelTests.Choice(several: true));

		editor.SeveralChoices[0].IsChecked = true;
		editor.SeveralChoices[2].IsChecked = true;

		// Act
		string? value = editor.GetValue();

		// Assert
		Assert.True(editor.IsSeveralChoices);
		Assert.Equal("staple,fold", value);
	}

	[Fact]
	public void GivenANumberWhenReadThenGivesItWithoutDecimals()
	{
		// Arrange
		VendorOptionEditorViewModel editor = new VendorOptionEditorViewModel(
			new VendorOption { Key = "ipp:copies-per-set", DisplayName = "Sets", Kind = VendorOptionKind.Number, MinValue = 1, MaxValue = 10 });

		editor.Number = 3;

		// Act
		string? value = editor.GetValue();

		// Assert
		Assert.True(editor.IsNumber);
		Assert.Equal(1, editor.Minimum);
		Assert.Equal(10, editor.Maximum);
		Assert.Equal("3", value);
	}

	[Theory]
	[InlineData("", null)]
	[InlineData("Accounts", "Accounts")]
	public void GivenTextWhenReadThenGivesItOrNothingWhenEmpty(string text, string? expected)
	{
		// Arrange — text is what was typed, or nothing
		VendorOptionEditorViewModel editor = new VendorOptionEditorViewModel(
			new VendorOption { Key = "ipp:job-account-id", DisplayName = "Account", Kind = VendorOptionKind.Text });

		editor.Text = text;

		// Act
		string? value = editor.GetValue();

		// Assert
		Assert.True(editor.IsText);
		Assert.Equal(expected, value);
	}

	private static VendorOption Choice(bool several)
	{
		return new VendorOption
		{
			Key = "ipp:finishings",
			DisplayName = "Finishing",
			AllowsSeveralValues = several,
			Choices =
			[
				new VendorOptionChoice { Value = "staple", DisplayName = "Staple" },
				new VendorOptionChoice { Value = "punch", DisplayName = "Punch" },
				new VendorOptionChoice { Value = "fold", DisplayName = "Fold" },
			],
		};
	}
}
