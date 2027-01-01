using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices;

public sealed class VendorSettingTests
{
	/// <summary>Gets a setting that takes several values.</summary>
	private static VendorOption Several
	{
		get
		{
			return PrintFormSetupBuilder.InkOption with { AllowsSeveralValues = true };
		}
	}

	[Fact]
	public void GivenAListWhenMadeThenTheDefaultIsNamedAndNothingIsSet()
	{
		// Arrange
		VendorOption option = PrintFormSetupBuilder.InkOption;

		// Act
		VendorSetting setting = new VendorSetting(option, null);

		// Assert
		Assert.Equal(DialogStrings.FormatPrinterDefaultNamed("Off"), setting.Choices[0].Label);
		Assert.Null(setting.GetValue());
	}

	[Fact]
	public void GivenSeveralValuesWhenTickedThenTheyAreSeparatedByCommas()
	{
		// Arrange
		VendorSetting setting = new VendorSetting(VendorSettingTests.Several, "on");

		// Act
		string? before = setting.GetValue();
		setting.Ticks[1].IsTicked = true;

		// Assert
		Assert.Equal("on", before);
		Assert.Equal("on,off", setting.GetValue());
	}

	[Theory]
	[InlineData("5", "5", false)]
	[InlineData("11", null, true)]
	[InlineData("1.5", null, true)]
	[InlineData(null, null, false)]
	public void GivenANumberWhenTypedThenItKeepsToThePrintersLimits(string? typed, string? expected, bool isProblem)
	{
		// Arrange — what was typed for a setting that takes 1 to 10, its value, and whether something is wrong
		VendorOption option = new VendorOption
		{
			Key = "ipp:passes",
			DisplayName = "Passes",
			Kind = VendorOptionKind.Number,
			MinValue = 1,
			MaxValue = 10
		};

		VendorSetting setting = new VendorSetting(option, null);

		// Act
		setting.Number = typed is null ? null : decimal.Parse(typed, System.Globalization.CultureInfo.InvariantCulture);

		// Assert
		Assert.Equal(expected, setting.GetValue());
		Assert.Equal(isProblem, setting.FindProblem() is not null);
	}

	[Theory]
	[InlineData("on", true)]
	[InlineData("on,off", true)]
	[InlineData("on,never", false)]
	public void GivenAValueWhenCheckedThenEveryPartHasToBeListed(string value, bool expected)
	{
		// Arrange — a value for a setting that takes several, and whether it takes this one
		VendorOption option = VendorSettingTests.Several;

		// Act
		bool takes = VendorSetting.Takes(option, value);

		// Assert
		Assert.Equal(expected, takes);
	}

	[Fact]
	public void GivenTextWhenStartedThenItIsKept()
	{
		// Arrange
		VendorOption option = new VendorOption { Key = "ipp:note", DisplayName = "Note", Kind = VendorOptionKind.Text };

		// Act
		VendorSetting setting = new VendorSetting(option, "For Sam");

		// Assert
		Assert.True(setting.IsText);
		Assert.Equal("For Sam", setting.GetValue());
	}

	[Fact]
	public void GivenAValueThePrinterDoesNotTakeWhenMadeThenItGoesBackAndTheOthersAreKept()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithStart(new PrintOptions
			{
				VendorOptions = new Dictionary<string, string> { ["ipp:ink-saving"] = "sometimes", ["windows:devmode"] = "AAAA" }
			})
			.BuildForm();

		// Act
		PrintOptions options = form.Build().Options!;

		// Assert
		Assert.Equal(PrintOptionKinds.VendorOptions, form.Unavailable);
		Assert.Equal("AAAA", Assert.Single(options.VendorOptions, pair => pair.Key == "windows:devmode").Value);
		Assert.Single(options.VendorOptions);
	}
}
