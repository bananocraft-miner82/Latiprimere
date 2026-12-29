using System.Text.RegularExpressions;
using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices;

/// <summary>Tests that the dialog knows every setting, and that its choices can be shared.</summary>
public sealed partial class OptionGroupsTests
{
	[Fact]
	public void GivenEverySettingLatiprimereHasWhenGroupedThenTheDialogKnowsIt()
	{
		// Arrange — the app sets the job's name and the output file itself
		const PrintOptionKinds setByTheApp = PrintOptionKinds.JobName | PrintOptionKinds.OutputFile;

		// Act
		PrintOptionKinds known = OptionGroups.All | setByTheApp;

		// Assert — a setting added to PrintOptions fails here until the dialog offers it, or it is listed above
		Assert.Equal(PrintFormSetupBuilder.AllKinds, known);
	}

	[Fact]
	public void GivenTheFormWhenListedThenItHasEachGroupsSettingsOnce()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder().BuildForm();

		// Act
		PrintOptionKinds[] groups =
		[
			OptionGroupsTests.Combine(form.Main.All), OptionGroupsTests.Combine(form.More.All), OptionGroupsTests.Combine(form.Office.All),
			OptionGroupsTests.Combine(form.Label.All)
		];

		// Assert
		Assert.Equal([OptionGroups.Main, OptionGroups.More, OptionGroups.Office, OptionGroups.Label], groups);
		Assert.Equal(form.All.Count, form.All.Select(option => option.Kind).Distinct().Count());
	}

	[Fact]
	public void GivenTheCodeToShareWhenReadThenItUsesNoAvaloniaTypes()
	{
		// Arrange — the source, copied beside the tests, as a dialog for another framework is to share it (ADR 0096, D2)
		string[] files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Files", "Shared"), "*.cs");

		// Act
		string[] offending = [.. files.Where(file => OptionGroupsTests.AvaloniaType().IsMatch(File.ReadAllText(file)))];

		// Assert
		Assert.NotEmpty(files);
		Assert.Empty(offending);
	}

	/// <summary>Finds Avalonia's own namespaces, but not this package's name.</summary>
	[GeneratedRegex(@"(?<!Latiprimere\.Dialogs\.)\bAvalonia\.[A-Z]")]
	private static partial Regex AvaloniaType();

	/// <summary>Puts settings' flags together.</summary>
	private static PrintOptionKinds Combine(IEnumerable<FormOption> options)
	{
		return options.Aggregate(PrintOptionKinds.None, (all, option) => all | option.Kind);
	}
}
