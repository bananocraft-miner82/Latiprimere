using System.Globalization;
using System.Runtime.CompilerServices;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fixtures;

/// <summary>
/// Runs the tests in English, whatever the computer's language, as many read the dialog's text.
/// </summary>
internal static class TestLanguage
{
	/// <summary>
	/// Sets the language, before any test runs.
	/// </summary>
	[ModuleInitializer]
	internal static void SetEnglish()
	{
		CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en");
		CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
	}
}
