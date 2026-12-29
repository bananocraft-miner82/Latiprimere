using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Latiprimere.Dialogs.Avalonia.Previewing;
using Latiprimere.Preview;

namespace Latiprimere.Dialogs.Avalonia;

/// <summary>
/// Shows a document as a printer would print it, one page at a time, with buttons to go to the others (ADR 0096, D6).
/// </summary>
/// <remarks>
/// <para>
/// Give it a <see cref="Preview"/> and a <see cref="Source"/>, and the printer and options of the job. When one changes,
/// the document is laid out again a moment later, off the UI thread, and the page shown stays until then. Pages that
/// won't print are faded, and the edges the printer can't print on are marked.
/// </para>
/// <para>
/// <b>Not exact everywhere:</b> where CUPS or the printer lays the document out, the preview is close, not the same
/// (<see cref="PrintPreview"/>).
/// </para>
/// </remarks>
[SuppressMessage
(
	"Reliability",
	"CA1001:Types that own disposable fields should be disposable",
	Justification = "Avalonia never disposes controls: the document is closed when the control leaves the window."
)]
public sealed class PrintPreviewView : UserControl
{
	/// <summary>Defines the <see cref="Preview"/> property.</summary>
	public static readonly StyledProperty<PrintPreview?> PreviewProperty =
		AvaloniaProperty.Register<PrintPreviewView, PrintPreview?>(nameof(Preview));

	/// <summary>Defines the <see cref="Source"/> property.</summary>
	public static readonly StyledProperty<PrintSource?> SourceProperty =
		AvaloniaProperty.Register<PrintPreviewView, PrintSource?>(nameof(Source));

	/// <summary>Defines the <see cref="Printer"/> property.</summary>
	public static readonly StyledProperty<IPrinter?> PrinterProperty =
		AvaloniaProperty.Register<PrintPreviewView, IPrinter?>(nameof(Printer));

	/// <summary>Defines the <see cref="Options"/> property.</summary>
	public static readonly StyledProperty<PrintOptions> OptionsProperty =
		AvaloniaProperty.Register<PrintPreviewView, PrintOptions>(nameof(Options), PrintOptions.Default, coerce: (_, value) => value ?? PrintOptions.Default);

	/// <summary>Defines the <see cref="PageNumber"/> property.</summary>
	public static readonly StyledProperty<int> PageNumberProperty =
		AvaloniaProperty.Register<PrintPreviewView, int>(nameof(PageNumber), 1, defaultBindingMode: BindingMode.TwoWay);

	/// <summary>Defines the <see cref="PageCount"/> property.</summary>
	public static readonly DirectProperty<PrintPreviewView, int> PageCountProperty =
		AvaloniaProperty.RegisterDirect<PrintPreviewView, int>(nameof(PageCount), view => view.PageCount);

	/// <summary>Defines the <see cref="Error"/> property.</summary>
	public static readonly DirectProperty<PrintPreviewView, Exception?> ErrorProperty =
		AvaloniaProperty.RegisterDirect<PrintPreviewView, Exception?>(nameof(Error), view => view.Error);

	/// <summary>The class of a control that shows it has the keyboard.</summary>
	private const string FocusVisible = ":focus-visible";

	/// <summary>Opens the document and draws its pages.</summary>
	private readonly PreviewLoader loader = new PreviewLoader(PreviewLoader.DefaultDelay);

	/// <summary>Shows the page.</summary>
	private readonly PageView page;

	/// <summary>Goes to the page before.</summary>
	private readonly Button previous;

	/// <summary>Goes to the page after.</summary>
	private readonly Button next;

	/// <summary>What the printer says about itself, or <see langword="null"/> for no printer.</summary>
	private PrinterFacts? facts;

	/// <summary>The window, which says how many pixels a unit has, while the control is in one.</summary>
	private TopLevel? window;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintPreviewView"/> class.
	/// </summary>
	public PrintPreviewView()
	{
		AvaloniaXamlLoader.Load(this);

		// All are in the control's own XAML
		this.FindControl<DockPanel>("Root")!.DataContext = this.loader;
		this.page = this.FindControl<PageView>("Page")!;
		this.previous = this.FindControl<Button>("Previous")!;
		this.next = this.FindControl<Button>("Next")!;
		this.page.SizeChanged += (sender, e) => this.MeasureRoom();
		this.loader.PropertyChanged += this.OnLoaderPropertyChanged;
	}

	/// <summary>Gets or sets what draws the pages, or <see langword="null"/> for no preview.</summary>
	public PrintPreview? Preview
	{
		get
		{
			return this.GetValue(PrintPreviewView.PreviewProperty);
		}
		set
		{
			this.SetValue(PrintPreviewView.PreviewProperty, value);
		}
	}

	/// <summary>Gets or sets the document, or <see langword="null"/> for none. Another one starts at its first page.</summary>
	public PrintSource? Source
	{
		get
		{
			return this.GetValue(PrintPreviewView.SourceProperty);
		}
		set
		{
			this.SetValue(PrintPreviewView.SourceProperty, value);
		}
	}

	/// <summary>
	/// Gets or sets the printer the job is for, which gives its default paper, its margins and whether it prints in
	/// colour. With <see langword="null"/>, <see cref="Options"/> has to give the paper.
	/// </summary>
	/// <remarks>It is asked once, when it is set; to ask again, set another <see cref="IPrinter"/>.</remarks>
	public IPrinter? Printer
	{
		get
		{
			return this.GetValue(PrintPreviewView.PrinterProperty);
		}
		set
		{
			this.SetValue(PrintPreviewView.PrinterProperty, value);
		}
	}

	/// <summary>Gets or sets the job's options. A binding that gives <see langword="null"/> gives the defaults.</summary>
	public PrintOptions Options
	{
		get
		{
			return this.GetValue(PrintPreviewView.OptionsProperty);
		}
		set
		{
			this.SetValue(PrintPreviewView.OptionsProperty, value);
		}
	}

	/// <summary>
	/// Gets or sets the page shown, from 1. One past the end becomes the last page once the document is open.
	/// </summary>
	public int PageNumber
	{
		get
		{
			return this.GetValue(PrintPreviewView.PageNumberProperty);
		}
		set
		{
			this.SetValue(PrintPreviewView.PageNumberProperty, value);
		}
	}

	/// <summary>
	/// Gets the number of pages, those that won't print included; 0 while no document is open. With several pages on each
	/// sheet, or a booklet, it is the number of sides.
	/// </summary>
	public int PageCount
	{
		get;
		private set
		{
			this.SetAndRaise(PrintPreviewView.PageCountProperty, ref field, value);
		}
	}

	/// <summary>
	/// Gets the exception that kept the document from being shown, or <see langword="null"/>. The control shows its
	/// message; this is for the app's log.
	/// </summary>
	public Exception? Error
	{
		get;
		private set
		{
			this.SetAndRaise(PrintPreviewView.ErrorProperty, ref field, value);
		}
	}

	/// <summary>Gets what opens the document and draws its pages.</summary>
	internal PreviewLoader Loader
	{
		get
		{
			return this.loader;
		}
	}

	/// <summary>
	/// Sets the printer the job is for, in place of <see cref="Printer"/>, where the dialog has already asked it what it
	/// can do.
	/// </summary>
	/// <param name="known">What it says about itself, or <see langword="null"/> for no printer.</param>
	internal void UsePrinter(PrinterFacts? known)
	{
		if (!ReferenceEquals(known, this.facts))
		{
			this.facts = known;
			this.Show();
		}
	}

	/// <inheritdoc/>
	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);

		this.window = TopLevel.GetTopLevel(this);

		if (this.window is not null)
		{
			this.window.ScalingChanged += this.OnScalingChanged;
		}

		this.MeasureRoom();
		this.Show();
	}

	/// <inheritdoc/>
	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnDetachedFromVisualTree(e);

		if (this.window is not null)
		{
			this.window.ScalingChanged -= this.OnScalingChanged;
			this.window = null;
		}

		// Opened again if the control comes back
		this.Show();
	}

	/// <inheritdoc/>
	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		ArgumentNullException.ThrowIfNull(change);

		base.OnPropertyChanged(change);

		if (change.Property == PrintPreviewView.PageNumberProperty)
		{
			this.loader.PageNumber = this.PageNumber;
		}
		else if (change.Property == PrintPreviewView.PrinterProperty)
		{
			this.UsePrinter(this.Printer is IPrinter printer ? new PrinterFacts(printer) : null);
		}
		else if (change.Property == PrintPreviewView.PreviewProperty
				 || change.Property == PrintPreviewView.SourceProperty
				 || change.Property == PrintPreviewView.OptionsProperty)
		{
			this.Show();
		}
	}

	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnKeyDown(e);

		if (!e.Handled && e.Key is Key.PageUp or Key.PageDown)
		{
			System.Windows.Input.ICommand turn = e.Key == Key.PageUp ? this.loader.ShowPreviousCommand : this.loader.ShowNextCommand;

			if (turn.CanExecute(null))
			{
				turn.Execute(null);
				e.Handled = true;
			}
		}
	}

	/// <summary>
	/// Shows the document, while the control is in a window and has all it needs.
	/// </summary>
	private void Show()
	{
		bool isReady = this.window is not null && this.Preview is not null && this.Source is not null;
		this.loader.Show(isReady ? new PreviewRequest(this.Preview!, this.Source!, this.facts, this.Options) : null); // Checked just above
	}

	/// <summary>
	/// Passes on the room for the page, in the screen's own pixels, so the page is sharp on a screen that is scaled.
	/// </summary>
	private void MeasureRoom()
	{
		double scaling = this.window?.RenderScaling ?? 1;
		this.loader.SetRoom(this.page.Room.Width * scaling, this.page.Room.Height * scaling);
	}

	/// <summary>
	/// Moves the keyboard to the page when the button it is on is about to be switched off, at the first or last page.
	/// Otherwise nothing would have it, and Page Up and Page Down wouldn't get here.
	/// </summary>
	private void KeepFocus()
	{
		Button? left = this.previous.IsFocused && !this.loader.ShowPreviousCommand.CanExecute(null) ? this.previous
					 : this.next.IsFocused && !this.loader.ShowNextCommand.CanExecute(null) ? this.next
					 : null;

		if (left is not null)
		{
			// Shown there only if it was shown on the button, so not after a click
			this.page.Focus(left.Classes.Contains(PrintPreviewView.FocusVisible) ? NavigationMethod.Directional : NavigationMethod.Unspecified);
		}
	}

	/// <summary>
	/// Follows a move to a screen that is scaled differently.
	/// </summary>
	/// <param name="sender">The window.</param>
	/// <param name="e">Nothing.</param>
	private void OnScalingChanged(object? sender, EventArgs e)
	{
		this.MeasureRoom();
	}

	/// <summary>
	/// Passes on what the app can read.
	/// </summary>
	/// <param name="sender">The loader.</param>
	/// <param name="e">What changed.</param>
	private void OnLoaderPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		switch (e.PropertyName)
		{
			case nameof(PreviewLoader.PageNumber):
				this.KeepFocus();
				this.SetCurrentValue(PrintPreviewView.PageNumberProperty, this.loader.PageNumber);
				break;

			case nameof(PreviewLoader.PageCount):
				this.PageCount = this.loader.PageCount;
				break;

			case nameof(PreviewLoader.Error):
				this.Error = this.loader.Error;
				break;
		}
	}
}
