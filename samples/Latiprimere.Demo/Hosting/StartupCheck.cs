using Avalonia.Threading;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.ViewModels;

namespace Latiprimere.Demo.Hosting;

/// <summary>
/// The start-up check, run with <c>--startup-check</c>: starts the demo, opens each page in turn, and gives the exit
/// code, so CI can see that a published build starts on each target (ADR 0068, "DA-7 in detail", decision 5).
/// </summary>
/// <remarks>
/// It checks what only a published build can get wrong, such as a native library that doesn't load or code the trimmer
/// removed, not what the pages show, which the tests cover. A print system that isn't there is skipped, as it would
/// be for a user, and isn't a failure.
/// </remarks>
internal sealed class StartupCheck
{
	/// <summary>The command-line switch that runs the check.</summary>
	public const string Switch = "--startup-check";

	private readonly TextWriter output;  // Where each page opened is written
	private readonly TextWriter error;   // Where a failure is written
	private readonly TimeSpan pageWait;  // How long each page is given to open
	private readonly List<Exception> unhandled = []; // Exceptions that reached the UI thread unhandled

	/// <summary>
	/// Initialises a new instance of the <see cref="StartupCheck"/> class.
	/// </summary>
	/// <param name="output">Where each page opened is written.</param>
	/// <param name="error">Where a failure is written.</param>
	/// <param name="pageWait">How long each page is given to open, or null for <see cref="DefaultPageWait"/>.</param>
	public StartupCheck(TextWriter output, TextWriter error, TimeSpan? pageWait = null)
	{
		ArgumentNullException.ThrowIfNull(output);
		ArgumentNullException.ThrowIfNull(error);

		this.output = output;
		this.error = error;
		this.pageWait = pageWait ?? StartupCheck.DefaultPageWait;
	}

	/// <summary>Gets how long the whole check may take.</summary>
	public static TimeSpan TimeLimit { get; } = TimeSpan.FromMinutes(2);

	/// <summary>Gets how long the scan dialog is open, to be drawn.</summary>
	public static TimeSpan DialogWait { get; } = TimeSpan.FromSeconds(1);

	/// <summary>Gets how long each page is given to open, as some pages' work goes on until they close.</summary>
	public static TimeSpan DefaultPageWait { get; } = TimeSpan.FromSeconds(15);

	/// <summary>
	/// Checks whether the command line asks for the check.
	/// </summary>
	/// <param name="args">The command line.</param>
	/// <returns>Whether it does.</returns>
	public static bool IsRequested(IReadOnlyList<string> args)
	{
		ArgumentNullException.ThrowIfNull(args);

		return args.Contains(StartupCheck.Switch, StringComparer.Ordinal);
	}

	/// <summary>
	/// Records an exception that reached the UI thread unhandled, which fails the check.
	/// </summary>
	/// <param name="exception">The exception.</param>
	public void RecordUnhandled(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		this.unhandled.Add(exception);
	}

	/// <summary>
	/// Starts the demo, opens each page in turn, and closes the last. Then opens the scan dialog and closes it, as no page
	/// shows it; nothing is scanned.
	/// </summary>
	/// <param name="viewModel">The main window, shown, and not yet started.</param>
	/// <param name="openScanDialog">Opens the scan dialog until its token is cancelled.</param>
	/// <param name="cancellationToken">Cancelled when the check runs out of time.</param>
	/// <returns>The exit code: 0 when every page opened, 1 otherwise.</returns>
	public async Task<int> RunAsync(MainWindowViewModel viewModel, Func<CancellationToken, Task> openScanDialog, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(viewModel);
		ArgumentNullException.ThrowIfNull(openScanDialog);

		try
		{
			await viewModel.InitializeCommand.ExecuteAsync(null).WaitAsync(cancellationToken);

			foreach (PageViewModel page in viewModel.Pages)
			{
				viewModel.SelectedPage = page;
				await this.WaitForPageAsync(page, cancellationToken);

				if (page.Error is ErrorInfo failure)
				{
					await this.error.WriteLineAsync(DemoStrings.FormatStartupCheckPageFailed(page.Title, failure.Title, failure.Message));

					return 1;
				}

				if (this.unhandled.Count > 0)
				{
					return await this.FailUnhandledAsync();
				}

				await this.output.WriteLineAsync(DemoStrings.FormatStartupCheckPageOpened(page.Title));
			}

			// The last page closed, so its work stops before the demo does; clearing the selection instead would have
			// the window's tabs choose the first page again
			viewModel.SelectedPage?.Deactivate();
			await StartupCheck.SettleAsync();

			if (!await StartupCheck.OpenAndCloseAsync(openScanDialog, cancellationToken))
			{
				await this.error.WriteLineAsync(DemoStrings.StartupCheckScanDialogClosed);

				return 1;
			}

			if (this.unhandled.Count > 0)
			{
				return await this.FailUnhandledAsync();
			}

			await this.output.WriteLineAsync(DemoStrings.StartupCheckScanDialog);
			await this.output.WriteLineAsync(DemoStrings.StartupCheckPassed);

			return 0;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			await this.error.WriteLineAsync(DemoStrings.FormatStartupCheckTimedOut(StartupCheck.TimeLimit.TotalSeconds));

			return 1;
		}
		catch (Exception exception)
		{
			// Whatever went wrong, the check fails and says why, rather than leaving the process to crash
			await this.error.WriteLineAsync(DemoStrings.FormatStartupCheckUnhandled(exception));

			return 1;
		}
	}

	/// <summary>
	/// Waits for a page to open: for its work to finish, or for the page wait where it goes on until the page
	/// closes, and on the Printers page for the printer chosen to show; then for the window to draw it.
	/// </summary>
	/// <param name="page">The page opened.</param>
	/// <param name="cancellationToken">Cancelled when the check runs out of time.</param>
	/// <returns>A task that completes once it has opened, or the wait is over.</returns>
	private async Task WaitForPageAsync(PageViewModel page, CancellationToken cancellationToken)
	{
		await Task.WhenAny(page.ActivationTask, Task.Delay(this.pageWait, cancellationToken));

		if (page is PrintersPageViewModel printers)
		{
			await Task.WhenAny(printers.SelectionTask, Task.Delay(this.pageWait, cancellationToken));
		}

		cancellationToken.ThrowIfCancellationRequested();
		await StartupCheck.SettleAsync();
	}

	/// <summary>
	/// Opens a dialog, gives it time to be drawn, and closes it.
	/// </summary>
	/// <param name="open">Opens it until its token is cancelled.</param>
	/// <param name="cancellationToken">Cancelled when the check runs out of time.</param>
	/// <returns>Whether it was open until then.</returns>
	private static async Task<bool> OpenAndCloseAsync(Func<CancellationToken, Task> open, CancellationToken cancellationToken)
	{
		using CancellationTokenSource closing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		closing.CancelAfter(StartupCheck.DialogWait);

		try
		{
			await open(closing.Token);

			return false;
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			await StartupCheck.SettleAsync();

			return true;
		}
	}

	/// <summary>
	/// Waits until the UI thread has laid out and drawn what is pending, so a view that fails to load fails now.
	/// </summary>
	/// <returns>A task that completes once it has.</returns>
	private static async Task SettleAsync()
	{
		// Background runs after layout and rendering
		await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
	}

	/// <summary>
	/// Writes each exception that reached the UI thread unhandled.
	/// </summary>
	/// <returns>The exit code for a failure, 1.</returns>
	private async Task<int> FailUnhandledAsync()
	{
		foreach (Exception exception in this.unhandled)
		{
			await this.error.WriteLineAsync(DemoStrings.FormatStartupCheckUnhandled(exception));
		}

		return 1;
	}
}
