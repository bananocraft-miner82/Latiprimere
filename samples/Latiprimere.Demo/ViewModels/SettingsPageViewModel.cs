using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Settings page: the print systems the demo uses, and their options.
/// </summary>
internal sealed class SettingsPageViewModel : PageViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="SettingsPageViewModel"/> class.
	/// </summary>
	public SettingsPageViewModel()
		: base(DemoStrings.SettingsPageTitle, DemoStrings.SettingsPageDescription)
	{
	}
}
