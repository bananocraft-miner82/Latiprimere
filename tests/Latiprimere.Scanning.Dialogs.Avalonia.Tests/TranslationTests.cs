using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests;

/// <summary>
/// The dialog in another language: every text users read is there, with the same values to fill in.
/// </summary>
public sealed partial class TranslationTests
{
	[Theory]
	[InlineData("nl")]
	public void GivenATranslationWhenComparedThenItHasEveryTextUsersReadAndTheSameValues(string language)
	{
		// Arrange — what only the app's developer reads stays in English, as exceptions are, and its comment says so
		XDocument english = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Files", "ScanDialogStrings.resx"));

		Dictionary<string, string> expected = english.Root!.Elements("data") // A .resx has a root
			.Where(data => data.Element("comment")?.Value.StartsWith("For the app's developer", StringComparison.Ordinal) != true)
			.ToDictionary(data => data.Attribute("name")!.Value, data => TranslationTests.FindValues(data.Element("value")!.Value)); // And each entry these

		// Act
		ResourceSet? translation = ScanDialogStrings.ResourceManager.GetResourceSet(CultureInfo.GetCultureInfo(language), true, false);

		// Assert
		Assert.NotNull(translation);

		Dictionary<string, string> actual = translation.Cast<DictionaryEntry>()
			.ToDictionary(entry => (string)entry.Key, entry => TranslationTests.FindValues((string)entry.Value!)); // All are text

		Assert.Equal(expected.OrderBy(pair => pair.Key, StringComparer.Ordinal), actual.OrderBy(pair => pair.Key, StringComparer.Ordinal));
	}

	/// <summary>Lists the values a text has filled in, such as {0}, in order.</summary>
	private static string FindValues(string text)
	{
		return string.Join(',', TranslationTests.ValuePattern().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal));
	}

	/// <summary>A value to fill in.</summary>
	[GeneratedRegex(@"\{\d+\}")]
	private static partial Regex ValuePattern();
}
