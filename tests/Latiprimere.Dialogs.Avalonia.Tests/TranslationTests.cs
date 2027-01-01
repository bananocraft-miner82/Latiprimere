using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Dialogs.Avalonia.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests;

/// <summary>
/// The dialog in another language: every text users read is there, with the same values to fill in.
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed partial class TranslationTests(HeadlessSessionFixture headless)
{
	[Theory]
	[InlineData("nl")]
	public void GivenATranslationWhenComparedThenItHasEveryTextUsersReadAndTheSameValues(string language)
	{
		// Arrange — what only the app's developer reads stays in English, as exceptions are, and its comment says so
		XDocument english = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Files", "DialogStrings.resx"));

		Dictionary<string, string> expected = english.Root!.Elements("data") // A .resx has a root
			.Where(data => data.Element("comment")?.Value.StartsWith("For the app's developer", StringComparison.Ordinal) != true)
			.ToDictionary(data => data.Attribute("name")!.Value, data => TranslationTests.FindValues(data.Element("value")!.Value)); // And each entry these

		// Act
		ResourceSet? translation = DialogStrings.ResourceManager.GetResourceSet(CultureInfo.GetCultureInfo(language), true, false);

		// Assert
		Assert.NotNull(translation);

		Dictionary<string, string> actual = translation.Cast<DictionaryEntry>()
			.ToDictionary(entry => (string)entry.Key, entry => TranslationTests.FindValues((string)entry.Value!)); // All are text

		Assert.Equal(expected.OrderBy(pair => pair.Key, StringComparer.Ordinal), actual.OrderBy(pair => pair.Key, StringComparer.Ordinal));
	}

	[Theory]
	[InlineData("nl-BE", "Afdrukken")]
	[InlineData("fr-FR", "Print")]
	public async Task GivenTheAppsLanguageWhenTheDialogOpensThenItIsInThatOrEnglish(string language, string title)
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentUICulture;

			try
			{
				// Arrange
				CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);

				OfficePrinter office = new OfficePrinter
				{
					Info = new PrinterInfo { Id = "test:office", Name = "Office", IsDefault = true },
					Capabilities = PrintFormSetupBuilder.EverythingPrinter
				};

				Window owner = new Window();
				owner.Show();

				// Act
				Task<PrintChoice?> choosing = new PrintDialog(new OfficeCatalog(office)).ChooseAsync(owner, null, TestContext.Current.CancellationToken);
				Window window = Assert.Single(owner.OwnedWindows);

				while (!((PrintDialogModel)window.DataContext!).CanChange) // The dialog's window always has one
				{
					await Task.Delay(5, TestContext.Current.CancellationToken);
				}

				window.UpdateLayout();
				string?[] texts = [.. window.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text)];
				window.Close();
				await choosing;

				// Assert
				Assert.Equal(title, window.Title);
				Assert.Contains(title, texts);
				owner.Close();
			}
			finally
			{
				CultureInfo.CurrentUICulture = before;
			}
		});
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
