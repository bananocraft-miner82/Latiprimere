using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// The print systems the demo registers, and its own settings, on the Settings page.
/// </summary>
internal sealed partial class DemoSectionViewModel : SectionViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DemoSectionViewModel"/> class.
	/// </summary>
	/// <param name="edited">Tells the page it was edited.</param>
	public DemoSectionViewModel(Action edited)
		: base(DemoStrings.DemoSectionTitle, null, edited)
	{
		this.StatusPollInterval = new NumberSettingViewModel(SettingsField.StatusPollInterval, edited);
		this.Load(new DemoSettings());
	}

	/// <summary>Gets or sets a value indicating whether CUPS is used.</summary>
	[ObservableProperty]
	public partial bool UseCups { get; set; }

	/// <summary>Gets or sets a value indicating whether the Windows spooler is used.</summary>
	[ObservableProperty]
	public partial bool UseWindows { get; set; }

	/// <summary>Gets or sets a value indicating whether network printers are reached directly over IPP.</summary>
	[ObservableProperty]
	public partial bool UseIpp { get; set; }

	/// <summary>Gets or sets a value indicating whether printers on port 9100 are reached over AppSocket.</summary>
	[ObservableProperty]
	public partial bool UseAppSocket { get; set; }

	/// <summary>Gets or sets a value indicating whether PDFium renders PDFs.</summary>
	[ObservableProperty]
	public partial bool UsePdfium { get; set; }

	/// <summary>Gets how often the Status tab reads a printer that can't say when its status changes, in seconds.</summary>
	public NumberSettingViewModel StatusPollInterval { get; }

	/// <summary>
	/// Shows saved settings.
	/// </summary>
	/// <param name="settings">The settings.</param>
	public void Load(DemoSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		this.UseCups = settings.PrintSystems.UseCups;
		this.UseWindows = settings.PrintSystems.UseWindows;
		this.UseIpp = settings.PrintSystems.UseIpp;
		this.UseAppSocket = settings.PrintSystems.UseAppSocket;
		this.UsePdfium = settings.PrintSystems.UsePdfium;
		this.StatusPollInterval.LoadSeconds(settings.StatusPollInterval);
	}

	/// <summary>
	/// Puts the section's settings, as edited, into settings.
	/// </summary>
	/// <param name="settings">The settings, with the rest.</param>
	/// <param name="check">Where to record what can't be read.</param>
	/// <returns>The settings with the section's.</returns>
	public DemoSettings Read(DemoSettings settings, OptionsCheck check)
	{
		ArgumentNullException.ThrowIfNull(settings);

		return settings with
		{
			PrintSystems = new PrintSystemSettings
			{
				UseCups = this.UseCups,
				UseWindows = this.UseWindows,
				UseIpp = this.UseIpp,
				UseAppSocket = this.UseAppSocket,
				UsePdfium = this.UsePdfium,
			},
			StatusPollInterval = this.StatusPollInterval.ReadSeconds(check, new DemoSettings().StatusPollInterval),
		};
	}

	/// <inheritdoc/>
	public override void ShowErrors(IReadOnlyDictionary<string, string> errors, ISet<string> shown)
	{
		base.ShowErrors(errors, shown);
		SectionViewModel.Show(errors, shown, this.StatusPollInterval);
	}

	/// <inheritdoc/>
	protected override void LoadDefaults()
	{
		this.Load(new DemoSettings());
	}
}
