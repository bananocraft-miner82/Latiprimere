using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels.Options;
using Latiprimere.Demo.ViewModels.Printers;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Settings page: the print systems the demo registers, and every option of each, edited together and applied
/// with one button (ADR 0068, "DA-5 in detail", decision 5). Apply is enabled only once something changed; the
/// library checks every value, and nothing is saved until it accepts them all; what it refused is shown beside each.
/// </summary>
internal sealed partial class SettingsPageViewModel : PageViewModel
{
	private readonly SettingsChanges changes;     // Checks, saves and applies the settings
	private readonly IPrintServices printServices; // Says when the print systems were built again, and what was refused
	private readonly ISessionPasswords passwords;  // The passwords given this session
	private DemoSettings loaded;                   // The settings shown before any edit
	private string loadedJson;                     // Those settings as the page reads them back, to compare edits with
	private bool loading;                          // Whether the settings are being shown, which isn't an edit
	private bool applying;                         // Whether the page is applying its own edits

	/// <summary>
	/// Initialises a new instance of the <see cref="SettingsPageViewModel"/> class.
	/// </summary>
	/// <param name="changes">Checks, saves and applies the settings.</param>
	/// <param name="printServices">Says when the print systems were built again, and what was refused.</param>
	/// <param name="passwords">The passwords given this session.</param>
	/// <param name="paths">Where the demo keeps its files.</param>
	public SettingsPageViewModel(SettingsChanges changes, IPrintServices printServices, ISessionPasswords passwords, IDemoPaths paths)
		: base(DemoStrings.SettingsPageTitle, DemoStrings.SettingsPageDescription)
	{
		ArgumentNullException.ThrowIfNull(changes);
		ArgumentNullException.ThrowIfNull(printServices);
		ArgumentNullException.ThrowIfNull(passwords);
		ArgumentNullException.ThrowIfNull(paths);

		this.changes = changes;
		this.printServices = printServices;
		this.passwords = passwords;
		this.SettingsFile = paths.SettingsFile;
		this.AddressStoreFile = Path.Combine(paths.DataDirectory, PrintSystemSetup.AddressStoreFileName);

		this.loading = true;
		this.Demo = new DemoSectionViewModel(this.OnEdited);
		this.Cups = new CupsSectionViewModel(this.OnEdited);
		this.Windows = new WindowsSectionViewModel(this.OnEdited);
		this.Ipp = new IppSectionViewModel(this.OnEdited);
		this.AppSocket = new AppSocketSectionViewModel(this.OnEdited);
		this.Pdfium = new PdfiumSectionViewModel(this.OnEdited);

		this.loaded = changes.Current;
		this.loadedJson = string.Empty;
		this.Reload();

		this.printServices.Changed += this.OnPrintServicesChanged;
	}

	/// <summary>Gets the print systems registered, and the demo's own settings.</summary>
	public DemoSectionViewModel Demo { get; }

	/// <summary>Gets CUPS's options.</summary>
	public CupsSectionViewModel Cups { get; }

	/// <summary>Gets the Windows spooler's options.</summary>
	public WindowsSectionViewModel Windows { get; }

	/// <summary>Gets network printers' options.</summary>
	public IppSectionViewModel Ipp { get; }

	/// <summary>Gets the options of printers on port 9100.</summary>
	public AppSocketSectionViewModel AppSocket { get; }

	/// <summary>Gets PDFium's options.</summary>
	public PdfiumSectionViewModel Pdfium { get; }

	/// <summary>Gets where the settings are saved.</summary>
	public string SettingsFile { get; }

	/// <summary>Gets where network printers' addresses are remembered.</summary>
	public string AddressStoreFile { get; }

	/// <summary>Gets the print systems whose saved options were refused, so they were built with their defaults.</summary>
	public ObservableCollection<ErrorInfo> RefusedSettings { get; } = [];

	/// <summary>Gets the print systems the catalog skipped when printers were last listed, and why.</summary>
	public ObservableCollection<SkippedPrintSystemViewModel> SkippedPrintSystems { get; } = [];

	/// <summary>Gets the work of reading which print systems are skipped after the edits were applied, which the tests wait for.</summary>
	public Task StatusTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets what the library refused that has no field of its own on the page.</summary>
	public ObservableCollection<string> OtherErrors { get; } = [];

	/// <summary>Gets or sets a value indicating whether anything was edited since the settings were shown.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
	[NotifyCanExecuteChangedFor(nameof(RevertCommand))]
	public partial bool IsDirty { get; set; }

	/// <summary>Gets or sets a value indicating whether the edits are being applied.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
	public partial bool IsApplying { get; set; }

	/// <summary>Gets or sets a value indicating whether the library refused something when the edits were last applied.</summary>
	[ObservableProperty]
	public partial bool HasRefusals { get; set; }

	/// <summary>Gets or sets a notice, as when the settings were changed elsewhere while edited here; or null.</summary>
	[ObservableProperty]
	public partial string? Notice { get; set; }

	/// <inheritdoc/>
	protected override Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// The settings may have changed elsewhere, as from a prompt, while the page was closed
		if (this.IsDirty)
		{
			this.ShowStatus();
		}
		else
		{
			this.Reload();
		}

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.printServices.Changed -= this.OnPrintServicesChanged;
		}

		base.Dispose(disposing);
	}

	/// <summary>
	/// Reads the settings as edited, into settings with the rest of them, such as the printer chosen last.
	/// </summary>
	/// <param name="settings">The settings with the rest.</param>
	/// <param name="check">Where to record what can't be read.</param>
	/// <returns>The settings.</returns>
	private DemoSettings Read(DemoSettings settings, OptionsCheck check)
	{
		return this.Demo.Read(settings, check) with
		{
			Cups = this.Cups.Read(check),
			Windows = this.Windows.Read(check),
			Ipp = this.Ipp.Read(check),
			AppSocket = this.AppSocket.Read(check),
			Pdfium = this.Pdfium.Read(check),
		};
	}

	/// <summary>
	/// Shows the settings in use, in place of any edits, and which passwords were given this session.
	/// </summary>
	private void Reload()
	{
		this.loading = true;

		try
		{
			this.loaded = this.changes.Current;
			this.Demo.Load(this.loaded);
			this.Cups.Load(this.loaded.Cups);
			this.Windows.Load(this.loaded.Windows);
			this.Ipp.Load(this.loaded.Ipp);
			this.AppSocket.Load(this.loaded.AppSocket);
			this.Pdfium.Load(this.loaded.Pdfium);
			this.Cups.SignIn.ShowPasswords(this.passwords);
			this.Windows.SignIn.ShowPasswords(this.passwords);
			this.Ipp.SignIn.ShowPasswords(this.passwords);
			this.ShowErrors(new OptionsCheck());
			this.loadedJson = SettingsPageViewModel.Serialize(this.Read(this.loaded, new OptionsCheck()));
		}
		finally
		{
			this.loading = false;
		}

		this.IsDirty = false;
		this.Notice = null;
		this.ShowStatus();
	}

	/// <summary>
	/// Shows what the library refused beside each field, and what has no field of its own above them all.
	/// </summary>
	/// <param name="check">What was refused.</param>
	private void ShowErrors(OptionsCheck check)
	{
		HashSet<string> shown = new HashSet<string>(StringComparer.Ordinal);

		this.Demo.ShowErrors(check.Errors, shown);
		this.Cups.ShowErrors(check.Errors, shown);
		this.Windows.ShowErrors(check.Errors, shown);
		this.Ipp.ShowErrors(check.Errors, shown);
		this.AppSocket.ShowErrors(check.Errors, shown);
		this.Pdfium.ShowErrors(check.Errors, shown);

		this.OtherErrors.Clear();

		foreach (KeyValuePair<string, string> error in check.Errors.Where(error => !shown.Contains(error.Key)))
		{
			this.OtherErrors.Add(error.Value);
		}

		this.HasRefusals = check.HasErrors;
	}

	/// <summary>
	/// Shows the print systems whose saved options were refused, and those the catalog skipped.
	/// </summary>
	private void ShowStatus()
	{
		this.RefusedSettings.Clear();

		foreach (ErrorInfo refused in this.printServices.RefusedSettings)
		{
			this.RefusedSettings.Add(refused);
		}

		this.SkippedPrintSystems.Clear();

		foreach (SkippedPrintSystem skipped in this.printServices.SkippedPrintSystems)
		{
			this.SkippedPrintSystems.Add(new SkippedPrintSystemViewModel(skipped));
		}
	}

	/// <summary>
	/// Notes whether anything differs from the settings shown, after an edit.
	/// </summary>
	private void OnEdited()
	{
		if (this.loading)
		{
			return;
		}

		this.IsDirty = SettingsPageViewModel.Serialize(this.Read(this.loaded, new OptionsCheck())) != this.loadedJson
			|| this.Cups.SignIn.HasNewPassword()
			|| this.Windows.SignIn.HasNewPassword()
			|| this.Ipp.SignIn.HasNewPassword();
	}

	/// <summary>
	/// Applies the edits: checks them all, and only if the library accepts them, gives the print systems the new
	/// passwords, saves the settings and builds the print systems again; else shows what was refused.
	/// </summary>
	/// <param name="cancellationToken">Cancels it.</param>
	/// <returns>A task that completes once they are applied, or refused.</returns>
	[RelayCommand(CanExecute = nameof(CanApply))]
	private async Task ApplyAsync(CancellationToken cancellationToken)
	{
		OptionsCheck check = new OptionsCheck();
		DemoSettings edited = this.Read(this.changes.Current, check);
		List<KeyValuePair<PasswordKey, string>> typed = [];

		this.Cups.SignIn.CollectPasswords(typed);
		this.Windows.SignIn.CollectPasswords(typed);
		this.Ipp.SignIn.CollectPasswords(typed);

		// Everything the library refuses, beside what couldn't be read, so every refusal is shown at once
		check.Add(this.changes.Check(edited));

		if (!check.HasErrors)
		{
			// The passwords first, so the print systems built have them; put back if the settings are refused
			List<KeyValuePair<PasswordKey, string?>> previous = [.. typed.Select(password => new KeyValuePair<PasswordKey, string?>(password.Key, this.passwords.Get(password.Key)))];

			foreach (KeyValuePair<PasswordKey, string> password in typed)
			{
				this.passwords.Set(password.Key, password.Value);
			}

			this.IsApplying = true;
			this.applying = true;

			try
			{
				check.Add(await this.changes.ApplyAsync(edited, cancellationToken));
			}
			finally
			{
				this.applying = false;
				this.IsApplying = false;
			}

			if (check.HasErrors)
			{
				foreach (KeyValuePair<PasswordKey, string?> password in previous)
				{
					this.passwords.Set(password.Key, password.Value);
				}
			}
		}

		if (check.HasErrors)
		{
			this.ShowErrors(check);
		}
		else
		{
			this.Reload();

			// The print systems were built again, so which of them are skipped is known only once printers are listed
			this.StatusTask = this.ReadSkippedAsync(this.ActiveToken);
		}
	}

	/// <summary>
	/// Lists the printers, to show which print systems the catalog now skips, and why.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes once they are shown.</returns>
	private async Task ReadSkippedAsync(CancellationToken cancellationToken)
	{
		PrinterListing listing;

		try
		{
			listing = await this.printServices.Catalog.GetPrinterListingAsync(cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed while reading; the Printers page lists them when it opens
			return;
		}
		catch (PrintException)
		{
			// The Printers page says what went wrong when it lists them
			return;
		}

		this.printServices.RecordListing(listing);
		this.ShowStatus();
	}

	/// <summary>
	/// Says whether there are edits to apply, and they aren't being applied already.
	/// </summary>
	/// <returns>Whether there are.</returns>
	private bool CanApply()
	{
		return this.IsDirty && !this.IsApplying;
	}

	/// <summary>
	/// Puts back the settings in use, in place of the edits.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsDirty))]
	private void Revert()
	{
		this.Reload();
	}

	/// <summary>
	/// Shows the settings again after the print systems were built again elsewhere, as by a prompt, unless they are
	/// being edited, when the page says so instead.
	/// </summary>
	/// <param name="sender">The print services.</param>
	/// <param name="e">Nothing.</param>
	private void OnPrintServicesChanged(object? sender, EventArgs e)
	{
		if (this.applying)
		{
			return;
		}

		if (this.IsDirty)
		{
			this.Notice = DemoStrings.SettingsChangedElsewhere;
			this.ShowStatus();
		}
		else
		{
			this.Reload();
		}
	}

	/// <summary>
	/// Writes settings as JSON, to compare them.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <returns>The JSON.</returns>
	private static string Serialize(DemoSettings settings)
	{
		return JsonSerializer.Serialize(settings, DemoSettingsJsonContext.Default.DemoSettings);
	}
}
