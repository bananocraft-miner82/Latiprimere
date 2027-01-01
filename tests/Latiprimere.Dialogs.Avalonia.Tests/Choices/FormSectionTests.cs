using Latiprimere.Dialogs.Avalonia.Choices;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices;

public sealed class FormSectionTests
{
	[Fact]
	public void GivenASettingWhenItIsNoLongerOfferedThenTheSectionGoes()
	{
		// Arrange
		FlagOption flag = new FlagOption(PrintOptionKinds.Hold, OptionPlacement.Offered, true);
		FormSection section = new FormSection("Office", [flag]);
		List<string?> changes = [];
		section.PropertyChanged += (sender, e) => changes.Add(e.PropertyName);
		(bool, bool) before = (section.IsShown, section.IsSet);

		// Act
		flag.IsOffered = false;

		// Assert — what isn't shown isn't counted as set either, as there is nothing to open the section for
		Assert.Equal((true, true), before);
		Assert.Equal((false, false), (section.IsShown, section.IsSet));
		Assert.Contains(nameof(FormSection.IsShown), changes);
	}
}
