using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// The Diagnostics page's Health tab: Latiprimere's health check, run on request for a printer picked here, starting
/// at the one chosen on the Printers page (ADR 0068, "DA-6 in detail", decision 3).
/// </summary>
internal sealed partial class HealthViewModel : ObservableObject, IDisposable
{
	private readonly IPrintServices printServices;    // Latiprimere, built from the settings
	private readonly ICurrentSettings settings;       // The printer chosen on the Printers page
	private readonly PrinterHealthCheckRunner runner; // Runs the check
	private readonly IClipboardWriter clipboard;      // Where Copy puts the text
	private bool printersAreStale = true;             // Whether the printers must be read when the tab opens
	private string? followedChoice;                   // The Printers page's choice the picker last followed
	private string? resultPrinterId;                  // The printer the result shown is for
	private CancellationToken openToken = new CancellationToken(canceled: true); // Cancelled when the page closes

	/// <summary>
	/// Initialises a new instance of the <see cref="HealthViewModel"/> class.
	/// </summary>
	/// <param name="printServices">Latiprimere, built from the settings.</param>
	/// <param name="settings">The settings, with the printer chosen on the Printers page.</param>
	/// <param name="runner">Runs the check.</param>
	/// <param name="clipboard">Where Copy puts the text.</param>
	public HealthViewModel(IPrintServices printServices, ICurrentSettings settings, PrinterHealthCheckRunner runner, IClipboardWriter clipboard)
	{
		ArgumentNullException.ThrowIfNull(printServices);
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(runner);
		ArgumentNullException.ThrowIfNull(clipboard);

		this.printServices = printServices;
		this.settings = settings;
		this.runner = runner;
		this.clipboard = clipboard;
		this.printServices.Changed += this.OnPrintServicesChanged;
	}

	/// <summary>Gets what the check does, and how long it may take.</summary>
	public static string IntroText
	{
		get
		{
			return DemoStrings.FormatHealthIntro(PrinterHealthCheckRunner.Timeout.TotalSeconds);
		}
	}

	/// <summary>Gets the printers that can be checked, from the catalog's listing.</summary>
	public ObservableCollection<HealthPrinterChoice> Printers { get; } = [];

	/// <summary>Gets the reading of the printers last started, which the tests wait for.</summary>
	public Task PrintersTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets the check last started, which the tests wait for.</summary>
	public Task CheckTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets or sets the printer to check, or null.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(CheckCommand))]
	public partial HealthPrinterChoice? SelectedPrinter { get; set; }

	/// <summary>Gets or sets a value indicating whether a check is running.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(CheckCommand))]
	public partial bool IsChecking { get; set; }

	/// <summary>Gets or sets what the last check gave, or null before one.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(CopyCommand))]
	public partial HealthCheckOutcome? Result { get; set; }

	/// <summary>Gets or sets why the printers couldn't be read or the check couldn't run, or null.</summary>
	[ObservableProperty]
	public partial ErrorInfo? Error { get; set; }

	/// <summary>
	/// Called when the page opens: reads the printers if they aren't read yet, and otherwise follows a printer chosen
	/// on the Printers page since.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	public void Open(CancellationToken cancellationToken)
	{
		this.openToken = cancellationToken;

		if (this.printersAreStale)
		{
			this.PrintersTask = this.ReloadPrintersAsync(cancellationToken);
		}
		else
		{
			this.FollowPrintersPageChoice();
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.printServices.Changed -= this.OnPrintServicesChanged;
	}

	/// <summary>
	/// Runs the check for the printer chosen.
	/// </summary>
	/// <returns>A task that completes once it has run, or failed.</returns>
	[RelayCommand(CanExecute = nameof(CanCheck))]
	private Task CheckAsync()
	{
		this.CheckTask = this.RunCheckAsync(this.openToken);

		return this.CheckTask;
	}

	/// <summary>
	/// Copies what the last check gave.
	/// </summary>
	/// <returns>A task that completes once it is copied.</returns>
	[RelayCommand(CanExecute = nameof(CanCopy))]
	private async Task CopyAsync()
	{
		if (this.Result is HealthCheckOutcome result)
		{
			await this.clipboard.SetTextAsync(result.ToText());
		}
	}

	/// <summary>
	/// Checks whether a check can start: a printer is chosen, and no check is running.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanCheck()
	{
		return this.SelectedPrinter != null && !this.IsChecking;
	}

	/// <summary>
	/// Checks whether there is a result to copy.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool CanCopy()
	{
		return this.Result != null;
	}

	/// <summary>
	/// Runs the check: a printer gone or not answering is a result, unhealthy, not an error; only the page closing
	/// stops it.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes once it has run.</returns>
	private async Task RunCheckAsync(CancellationToken cancellationToken)
	{
		if (this.SelectedPrinter is not HealthPrinterChoice printer)
		{
			return;
		}

		this.IsChecking = true;
		this.Error = null;

		try
		{
			HealthCheckOutcome outcome = await this.runner.CheckAsync(this.printServices.Catalog, printer.Id, cancellationToken);

			// Shown only if that printer is still the one picked
			if (this.SelectedPrinter?.Id == printer.Id)
			{
				this.resultPrinterId = printer.Id;
				this.Result = outcome;
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed: nothing to show
		}
		catch (Exception exception) when (exception is PrintException or InvalidOperationException)
		{
			this.Error = ErrorPresenter.Describe(exception);
		}
		finally
		{
			this.IsChecking = false;
		}
	}

	/// <summary>
	/// Clears the result when another printer is picked, so the result shown is always for the printer picked.
	/// </summary>
	/// <param name="value">The printer picked, or null.</param>
	partial void OnSelectedPrinterChanged(HealthPrinterChoice? value)
	{
		if (value?.Id != this.resultPrinterId)
		{
			this.resultPrinterId = null;
			this.Result = null;
		}
	}

	/// <summary>
	/// Reads the printers that can be checked, choosing the one chosen on the Printers page, else the first.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes once they are read, or the read has failed or was stopped.</returns>
	private async Task ReloadPrintersAsync(CancellationToken cancellationToken)
	{
		this.printersAreStale = false;
		this.Printers.Clear();
		this.SelectedPrinter = null;

		PrinterListing listing;

		try
		{
			listing = await this.printServices.Catalog.GetPrinterListingAsync(cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed while reading; read when it next opens
			this.printersAreStale = true;

			return;
		}
		catch (PrintException exception)
		{
			// Tried again when the page next opens
			this.printersAreStale = true;
			this.Error = ErrorPresenter.Describe(exception);

			return;
		}

		this.Error = null;

		foreach (PrinterInfo printer in listing.Printers)
		{
			string text = printer.PrintSystemName is string printSystem
				? DemoStrings.FormatHealthPrinter(printer.Name, printSystem)
				: printer.Name;

			this.Printers.Add(new HealthPrinterChoice(printer.Id, text));
		}

		this.followedChoice = null;
		this.FollowPrintersPageChoice();
		this.SelectedPrinter ??= this.Printers.FirstOrDefault();
	}

	/// <summary>
	/// Chooses the printer chosen on the Printers page, if it has changed since the picker last followed it, so a
	/// printer picked here stays picked until another is chosen there.
	/// </summary>
	private void FollowPrintersPageChoice()
	{
		string? chosen = this.settings.Current.LastPrinterId;

		if (chosen == null || chosen == this.followedChoice)
		{
			return;
		}

		if (this.Printers.FirstOrDefault(choice => choice.Id == chosen) is HealthPrinterChoice choice)
		{
			this.followedChoice = chosen;
			this.SelectedPrinter = choice;
		}
	}

	/// <summary>
	/// Reads the printers again from the print systems just built, now if the page is open, else when it opens.
	/// </summary>
	/// <param name="sender">The print services.</param>
	/// <param name="e">Nothing.</param>
	private void OnPrintServicesChanged(object? sender, EventArgs e)
	{
		this.printersAreStale = true;
		this.Printers.Clear();
		this.SelectedPrinter = null;

		if (!this.openToken.IsCancellationRequested)
		{
			this.PrintersTask = this.ReloadPrintersAsync(this.openToken);
		}
	}
}
