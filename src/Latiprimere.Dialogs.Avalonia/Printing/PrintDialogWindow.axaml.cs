using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Files;
using Latiprimere.Preview;

namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// The print dialog's window (ADR 0096).
/// </summary>
internal sealed class PrintDialogWindow : Window
{
	/// <summary>How wide the settings are beside a preview.</summary>
	private const double SettingsWidth = 400;

	/// <summary>The dialog's logic, or <see langword="null"/> in a designer.</summary>
	private readonly PrintDialogModel? model;

	/// <summary>The document the preview shows, or <see langword="null"/> without a preview.</summary>
	private readonly PrintSource? previewed;

	/// <summary>The preview.</summary>
	private readonly PrintPreviewView view;

	/// <summary>The button that prints.</summary>
	private readonly Button print;

	/// <summary>The button that cancels.</summary>
	private readonly Button cancel;

	/// <summary>The button that saves the document as a PDF, with a menu to do so with the print settings.</summary>
	private readonly SplitButton save;

	/// <summary>The button that opens the driver's settings window.</summary>
	private readonly Button settings;

	/// <summary>Whether the logic has asked for the window to close.</summary>
	private bool isDone;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintDialogWindow"/> class, which Avalonia's designer needs.
	/// </summary>
	public PrintDialogWindow()
	{
		AvaloniaXamlLoader.Load(this);

		// All are in the window's own XAML
		this.view = this.FindControl<PrintPreviewView>("Preview")!;
		this.print = this.FindControl<Button>("PrintButton")!;
		this.cancel = this.FindControl<Button>("CancelButton")!;
		this.save = this.FindControl<SplitButton>("SaveButton")!;
		this.settings = this.FindControl<Button>("SettingsButton")!;
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintDialogWindow"/> class.
	/// </summary>
	/// <param name="model">The dialog's logic.</param>
	/// <param name="source">The document, or <see langword="null"/>.</param>
	/// <param name="preview">Draws its pages, or <see langword="null"/>.</param>
	public PrintDialogWindow(PrintDialogModel model, PrintSource? source, PrintPreview? preview)
		: this()
	{
		ArgumentNullException.ThrowIfNull(model);

		this.model = model;
		model.FilePicker = new StoragePdfFilePicker(this.StorageProvider, completesNames: !OperatingSystem.IsLinux());
		this.DataContext = model;

		// Raw data has no pages to show
		if (preview is not null && source is not null && source.Format != DocumentFormat.Raw)
		{
			this.previewed = source;
			this.view.Preview = preview;
			this.MakeRoomForPreview();
		}

		model.PropertyChanged += this.Model_PropertyChanged;
		model.CloseRequested += this.Model_CloseRequested;
		model.ProblemFound += this.Model_ProblemFound;
	}

	/// <summary>Gets the preview's work, which never fails, and ends soon after the window closes.</summary>
	public Task Previewing
	{
		get
		{
			return this.view.Loader.Work;
		}
	}

	/// <summary>
	/// Makes the window no larger than the screen has room for, as with large scaling: Avalonia only moves it there. Its
	/// settings scroll, so the buttons stay in sight.
	/// </summary>
	/// <param name="screen">The size of the screen without its taskbar, in the window's own units.</param>
	public void LimitTo(Size screen)
	{
		(double width, double height) = DialogRoom.Find(screen.Width, screen.Height);
		this.MinWidth = Math.Min(this.MinWidth, width);
		this.MinHeight = Math.Min(this.MinHeight, height);
		this.Width = Math.Min(this.Width, width);
		this.Height = Math.Min(this.Height, height);
	}

	/// <inheritdoc/>
	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);

		if (this.model is PrintDialogModel current)
		{
			// Only Windows' drivers have a window to belong to it
			current.OwnerWindow = this.TryGetPlatformHandle() is { HandleDescriptor: "HWND" } handle ? handle.Handle : 0;

			// It says itself what fails
			_ = current.StartAsync();
		}
	}

	/// <inheritdoc/>
	protected override void OnClosing(WindowClosingEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		// Closing the window cancels the job, as the button does, and waits to know whether it was sent or saved. When the app or the
		// computer is closing, there is no time for that
		if (this.model is PrintDialogModel current
			&& (current.IsSending || current.IsSaving)
			&& !this.isDone
			&& e.CloseReason is WindowCloseReason.WindowClosing or WindowCloseReason.Undefined)
		{
			e.Cancel = true;
			current.Abandon();
		}

		base.OnClosing(e);
	}

	/// <inheritdoc/>
	protected override void OnClosed(EventArgs e)
	{
		this.model?.Stop();

		base.OnClosed(e);
	}

	/// <summary>
	/// Puts the preview beside the settings.
	/// </summary>
	private void MakeRoomForPreview()
	{
		Grid root = this.FindControl<Grid>("Root")!; // In the window's own XAML

		root.ColumnDefinitions = new ColumnDefinitions
		{
			new ColumnDefinition(GridLength.Star),
			new ColumnDefinition(PrintDialogWindow.SettingsWidth, GridUnitType.Pixel)
		};

		Grid.SetColumn(this.FindControl<Grid>("Settings")!, 1); // Likewise
		this.view.IsVisible = true;
		this.Width = 920;
		this.Height = 660;
		this.MinWidth = 680;
	}

	/// <summary>
	/// Follows the logic: what the preview shows, and where the keyboard is while the job is sent.
	/// </summary>
	/// <param name="sender">The logic.</param>
	/// <param name="e">What changed.</param>
	private void Model_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (this.model is not PrintDialogModel current)
		{
			return;
		}

		switch (e.PropertyName)
		{
			case nameof(PrintDialogModel.Form):
			case nameof(PrintDialogModel.PreviewOptions):
				if (this.previewed is not null)
				{
					this.view.UsePrinter(current.Facts);
					this.view.Options = current.PreviewOptions ?? PrintOptions.Default;
					this.view.Source = current.Form is null ? null : this.previewed;
				}

				break;

			case nameof(PrintDialogModel.IsSending):
				// The button that had the keyboard can't be used now, and a screen reader would lose its place
				Dispatcher.UIThread.Post(() => (current.IsSending ? this.cancel : this.print).Focus());
				break;

			case nameof(PrintDialogModel.IsWritingPdf) when current.IsWritingPdf:
				Dispatcher.UIThread.Post(() => this.cancel.Focus());
				break;

			case nameof(PrintDialogModel.IsSaving) when !current.IsSaving:
				// Back to where the user was, as for the driver's window
				Dispatcher.UIThread.Post(() => this.save.Focus(), DispatcherPriority.Send);
				break;

			case nameof(PrintDialogModel.IsShowingSettings):
				// Back to where the user was, before the button that prints takes the keyboard
				if (!current.IsShowingSettings)
				{
					Dispatcher.UIThread.Post(() => this.settings.Focus(), DispatcherPriority.Send);
				}

				break;

			case nameof(PrintDialogModel.CanChange):
				Dispatcher.UIThread.Post(this.FocusPrint);

				break;
		}
	}

	/// <summary>
	/// Puts the keyboard on the button that prints, unless the user has it somewhere already.
	/// </summary>
	private void FocusPrint()
	{
		if (this.model is { CanChange: true } && this.FocusManager?.GetFocusedElement() is null)
		{
			this.print.Focus();
		}
	}

	/// <summary>
	/// Closes the window, as the logic is done.
	/// </summary>
	/// <param name="sender">The logic.</param>
	/// <param name="e">Nothing.</param>
	private void Model_CloseRequested(object? sender, EventArgs e)
	{
		this.isDone = true;
		this.Close();
	}

	/// <summary>
	/// Goes to the setting that has to be put right, once it is shown.
	/// </summary>
	/// <param name="sender">The logic.</param>
	/// <param name="e">The setting, or <see cref="PrintOptionKinds.None"/> when it isn't one setting.</param>
	private void Model_ProblemFound(object? sender, PrintOptionKinds e)
	{
		// More settings may only now be opening
		Dispatcher.UIThread.Post
		(
			() =>
			{
				Control? setting = this.GetVisualDescendants()
					.OfType<Control>()
					.FirstOrDefault(control => control is TextBox or ComboBox or CheckBox && PrintDialogWindow.FindOption(control)?.Kind == e);

				setting?.BringIntoView();
				setting?.Focus(NavigationMethod.Directional);
			},
			DispatcherPriority.Background
		);
	}

	/// <summary>
	/// Finds the setting a control is for.
	/// </summary>
	/// <param name="control">The control.</param>
	/// <returns>The setting, or <see langword="null"/>.</returns>
	private static FormOption? FindOption(Control control)
	{
		return control.GetSelfAndVisualAncestors().OfType<Control>().Select(each => each.DataContext).OfType<FormOption>().FirstOrDefault();
	}
}
