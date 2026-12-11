using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.AppSocket;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// The options of printers on port 9100 on the Settings page: every property of <see cref="AppSocketOptions"/>.
/// </summary>
internal sealed partial class AppSocketSectionViewModel : SectionViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="AppSocketSectionViewModel"/> class.
	/// </summary>
	/// <param name="edited">Tells the page it was edited.</param>
	public AppSocketSectionViewModel(Action edited)
		: base(DemoStrings.AppSocketSectionTitle, SettingsField.AppSocket, edited)
	{
		this.Printers = new RowListViewModel(SettingsField.AppSocketPrinters, edited);
		this.DefaultPrinterAddress = new TextSettingViewModel(SettingsField.AppSocketDefaultPrinter, edited);
		this.ConnectTimeout = new NumberSettingViewModel(SettingsField.AppSocketConnectTimeout, edited);
		this.BusyRetryDuration = new NumberSettingViewModel(SettingsField.AppSocketBusyRetryDuration, edited);
		this.UploadStallTimeout = new NumberSettingViewModel(SettingsField.AppSocketUploadStallTimeout, edited, optional: true);
		this.CloseTimeout = new NumberSettingViewModel(SettingsField.AppSocketCloseTimeout, edited);
		this.Load(new AppSocketSettings());
	}

	/// <summary>Gets the printers: each one's address, then its name.</summary>
	public RowListViewModel Printers { get; }

	/// <summary>Gets the default printer's address: empty for none.</summary>
	public TextSettingViewModel DefaultPrinterAddress { get; }

	/// <summary>Gets or sets a value indicating whether a printer ID may name any address.</summary>
	[ObservableProperty]
	public partial bool AllowAnyPrinterAddress { get; set; }

	/// <summary>Gets the longest wait for a connection to open, in seconds.</summary>
	public NumberSettingViewModel ConnectTimeout { get; }

	/// <summary>Gets how long to keep trying a printer that refuses the connection, in seconds.</summary>
	public NumberSettingViewModel BusyRetryDuration { get; }

	/// <summary>Gets the longest a printer may go without taking more of a job, in seconds: empty for no limit.</summary>
	public NumberSettingViewModel UploadStallTimeout { get; }

	/// <summary>Gets the longest wait for the printer to close the connection once a job is sent, in seconds.</summary>
	public NumberSettingViewModel CloseTimeout { get; }

	/// <summary>Gets or sets a value indicating whether a printer's status is read by opening a connection to it.</summary>
	[ObservableProperty]
	public partial bool CheckConnectionForStatus { get; set; }

	/// <summary>
	/// Shows saved settings.
	/// </summary>
	/// <param name="settings">The settings.</param>
	public void Load(AppSocketSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		this.Printers.Load(settings.Printers.Select(printer => (printer.Address, printer.Name ?? string.Empty)));
		this.DefaultPrinterAddress.Load(settings.DefaultPrinterAddress);
		this.AllowAnyPrinterAddress = settings.AllowAnyPrinterAddress;
		this.ConnectTimeout.LoadSeconds(settings.ConnectTimeout);
		this.BusyRetryDuration.LoadSeconds(settings.BusyRetryDuration);
		this.UploadStallTimeout.LoadSeconds(settings.UploadStallTimeout);
		this.CloseTimeout.LoadSeconds(settings.CloseTimeout);
		this.CheckConnectionForStatus = settings.CheckConnectionForStatus;
	}

	/// <summary>
	/// Reads the settings as edited.
	/// </summary>
	/// <param name="check">Where to record what can't be read.</param>
	/// <returns>The settings.</returns>
	public AppSocketSettings Read(OptionsCheck check)
	{
		AppSocketSettings defaults = new AppSocketSettings();

		return new AppSocketSettings
		{
			Printers = [.. this.Printers.Rows.Select(row => new SocketPrinter { Address = row.First.Trim(), Name = string.IsNullOrWhiteSpace(row.Second) ? null : row.Second.Trim() })],
			DefaultPrinterAddress = this.DefaultPrinterAddress.Value,
			AllowAnyPrinterAddress = this.AllowAnyPrinterAddress,
			ConnectTimeout = this.ConnectTimeout.ReadSeconds(check, defaults.ConnectTimeout),
			BusyRetryDuration = this.BusyRetryDuration.ReadSeconds(check, defaults.BusyRetryDuration),
			UploadStallTimeout = this.UploadStallTimeout.ReadSeconds(check, defaults.UploadStallTimeout),
			CloseTimeout = this.CloseTimeout.ReadSeconds(check, defaults.CloseTimeout),
			CheckConnectionForStatus = this.CheckConnectionForStatus,
		};
	}

	/// <inheritdoc/>
	public override void ShowErrors(IReadOnlyDictionary<string, string> errors, ISet<string> shown)
	{
		base.ShowErrors(errors, shown);
		this.Printers.ShowErrors(errors, shown);
		SectionViewModel.Show(errors, shown, this.DefaultPrinterAddress);
		SectionViewModel.Show(errors, shown, this.ConnectTimeout);
		SectionViewModel.Show(errors, shown, this.BusyRetryDuration);
		SectionViewModel.Show(errors, shown, this.UploadStallTimeout);
		SectionViewModel.Show(errors, shown, this.CloseTimeout);
	}

	/// <inheritdoc/>
	protected override void LoadDefaults()
	{
		this.Load(new AppSocketSettings());
	}
}
