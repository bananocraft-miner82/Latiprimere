using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels.Prompts;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The main window: its pages, a notice when something needs the user's attention, and the status bar.
/// </summary>
internal sealed partial class MainWindowViewModel : ObservableObject
{
	private readonly ICurrentSettings settings;     // Reads the saved settings at start-up
	private readonly IPrintServices printServices; // Latiprimere, built from the settings
	private bool started;                          // Whether the settings are read and the print systems built

	/// <summary>
	/// Initialises a new instance of the <see cref="MainWindowViewModel"/> class.
	/// </summary>
	/// <param name="settings">The settings in use, read at start-up.</param>
	/// <param name="printServices">Latiprimere, built from the settings.</param>
	/// <param name="pages">The pages, in the order of their tabs.</param>
	/// <param name="appInfo">What the demo is running on.</param>
	/// <param name="prompts">The prompt shown over the window, such as signing in.</param>
	/// <param name="handoff">The Designer and Scan pages' hand-off, which opens the Printers page; <see langword="null"/> without one.</param>
	public MainWindowViewModel(
		ICurrentSettings settings,
		IPrintServices printServices,
		IEnumerable<PageViewModel> pages,
		AppInfo appInfo,
		PromptHostViewModel prompts,
		DesignHandoff? handoff = null)
	{
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(printServices);
		ArgumentNullException.ThrowIfNull(pages);
		ArgumentNullException.ThrowIfNull(appInfo);
		ArgumentNullException.ThrowIfNull(prompts);

		this.settings = settings;
		this.printServices = printServices;
		this.Pages = [.. pages];
		this.Prompts = prompts;

		if (handoff is not null)
		{
			handoff.Offered += this.OnDesignOffered;
		}

		this.StatusText = DemoStrings.FormatStatusBar(
			appInfo.LatiprimereVersion,
			appInfo.OperatingSystem,
			appInfo.Architecture,
			appInfo.Runtime);
	}

	/// <summary>Gets the pages, in the order of their tabs.</summary>
	public IReadOnlyList<PageViewModel> Pages { get; }

	/// <summary>Gets the prompt shown over the window, such as signing in, and the commands that open one.</summary>
	public PromptHostViewModel Prompts { get; }

	/// <summary>Gets what the status bar says: Latiprimere's version and what the demo runs on.</summary>
	public string StatusText { get; }

	/// <summary>Gets or sets the page whose tab is open, or null before the demo has started.</summary>
	[ObservableProperty]
	public partial PageViewModel? SelectedPage { get; set; }

	/// <summary>Gets or sets a notice for the user above the pages, or null when there is none.</summary>
	[ObservableProperty]
	public partial string? Notice { get; set; }

	/// <summary>
	/// Starts the demo: reads the settings, builds Latiprimere's print systems from them, and opens the first page.
	/// </summary>
	/// <param name="cancellationToken">Cancels starting.</param>
	/// <returns>A task that completes once the first page is open.</returns>
	[RelayCommand]
	private async Task InitializeAsync(CancellationToken cancellationToken)
	{
		// Read the saved settings; when they can't be read, the defaults are used and the user told why
		SettingsLoadResult loaded = await this.settings.LoadAsync(cancellationToken);

		this.Notice = loaded.Outcome switch
		{
			SettingsLoadOutcome.SetAside => DemoStrings.FormatSettingsSetAsideNotice(loaded.SetAsidePath),
			SettingsLoadOutcome.Unreadable => DemoStrings.SettingsUnreadableNotice,
			_ => null,
		};

		// Build the print systems from them, and only then open a page, which uses them: the one the window's tabs
		// chose while starting, else the first
		await this.printServices.ApplyAsync(loaded.Settings, cancellationToken);

		this.started = true;

		if (this.SelectedPage == null)
		{
			this.SelectedPage = this.Pages[0];
		}
		else
		{
			this.SelectedPage.Activate();
		}
	}

	/// <summary>
	/// Closes the notice.
	/// </summary>
	[RelayCommand]
	private void DismissNotice()
	{
		this.Notice = null;
	}

	/// <summary>
	/// Opens the Printers page, whose printer's Print tab takes the file the Designer or Scan page handed over.
	/// </summary>
	/// <param name="sender">The hand-off.</param>
	/// <param name="e">Nothing.</param>
	private void OnDesignOffered(object? sender, EventArgs e)
	{
		this.SelectedPage = this.Pages.OfType<PrintersPageViewModel>().FirstOrDefault() ?? this.SelectedPage;
	}

	/// <summary>
	/// Closes the page that was open and opens the one selected, so only the open page does any work. Before the demo
	/// has started, a page chosen, as the window's tabs choose their first as soon as they have pages, waits for it.
	/// </summary>
	/// <param name="oldValue">The page that was open, if any.</param>
	/// <param name="newValue">The page now open, if any.</param>
	partial void OnSelectedPageChanged(PageViewModel? oldValue, PageViewModel? newValue)
	{
		oldValue?.Deactivate();

		if (this.started)
		{
			newValue?.Activate();
		}
	}
}
