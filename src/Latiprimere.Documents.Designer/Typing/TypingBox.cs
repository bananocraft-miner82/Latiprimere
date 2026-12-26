using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer.Typing;

/// <summary>
/// The text box over a text on the pages (ADR 0081 as amended on 2026-12-26, step 5): Avalonia's own, for its caret,
/// selection, clipboard, input methods and accessibility, with its words drawn in the text's styles.
/// </summary>
internal sealed class TypingBox : TextBox
{
	/// <summary>The words, once the template has made them.</summary>
	private TypingPresenter? presenter;

	/// <summary>Whether the words have changed and the view model doesn't have them yet.</summary>
	private bool isAhead;

	/// <summary>Whether the text box is being given the view model's words.</summary>
	private bool isShowing;

	/// <summary>
	/// Initialises a new instance of the <see cref="TypingBox"/> class.
	/// </summary>
	/// <param name="typing">What's typed.</param>
	public TypingBox(TypingViewModel typing)
	{
		ArgumentNullException.ThrowIfNull(typing);

		this.Typing = typing;
		this.AcceptsReturn = true;
		this.NewLine = "\n";
		this.TextWrapping = TextWrapping.Wrap;
		this.ClearSelectionOnLostFocus = false;

		// The typing has an undo of its own, which knows the styles
		this.IsUndoEnabled = false;
		this.MinWidth = 0;
		this.MinHeight = 0;
		this.Padding = default;
		this.BorderThickness = default;

		this.TextAlignment = typing.Alignment switch
		{
			Documents.TextAlignment.Center => Avalonia.Media.TextAlignment.Center,
			Documents.TextAlignment.Right  => Avalonia.Media.TextAlignment.Right,
			_                              => Avalonia.Media.TextAlignment.Left
		};

		this.Template = new FuncControlTemplate<TypingBox>((box, names) => box.Make(names));
		Avalonia.Automation.AutomationProperties.SetName(this, DesignerStrings.TypingBox);
		this.PastingFromClipboard += this.OnPasting;
		this.ShowTyping();
	}

	/// <summary>Gets what's typed.</summary>
	public TypingViewModel Typing { get; }

	/// <summary>Gets the words with their styles.</summary>
	public TypedText Typed
	{
		get
		{
			return this.Typing.Text;
		}
	}

	/// <summary>Gets the style around them.</summary>
	public TextStyle Around
	{
		get
		{
			return this.Typing.Around;
		}
	}

	/// <summary>Gets the last paste, which can still be waiting for the clipboard, or <see langword="null"/>.</summary>
	public Task? Pasting { get; private set; }

	/// <summary>Gets or sets how many device-independent pixels a point is, at the pages' zoom.</summary>
	public double Scale { get; set; } = 1;

	/// <summary>Gets the words, to find where they are, once the template has made them.</summary>
	public TypingPresenter? Words
	{
		get
		{
			return this.presenter;
		}
	}

	/// <inheritdoc/>
	protected override Type StyleKeyOverride
	{
		get
		{
			return typeof(TextBox);
		}
	}

	/// <summary>
	/// Shows the view model's words and selection, as after an undo or a property put in.
	/// </summary>
	public void ShowTyping()
	{
		TypedState state = this.Typing.State;
		this.isShowing = true;

		try
		{
			this.Text = state.Text.Text;
			this.CaretIndex = state.Caret;
			this.SelectionStart = state.Anchor;
			this.SelectionEnd = state.Caret;
			this.isAhead = false;
		}
		finally
		{
			this.isShowing = false;
		}

		this.presenter?.ShowAgain();
	}

	/// <summary>
	/// Gives the view model what was typed, if it hasn't it yet.
	/// </summary>
	public void Tell()
	{
		if (!this.isAhead)
		{
			return;
		}

		this.isAhead = false;

		if (!this.Typing.Edited(this.Text ?? string.Empty, this.CaretIndex))
		{
			this.ShowTyping();
		}

		this.presenter?.ShowAgain();
	}

	/// <inheritdoc/>
	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		ArgumentNullException.ThrowIfNull(change);

		base.OnPropertyChanged(change);

		if (this.Typing is null || this.isShowing)
		{
			return;
		}

		if (change.Property == TextBox.TextProperty)
		{
			// Told once the caret has moved too, which is what says where the edit was: straight after a key, or, for
			// anything else such as a paste, as soon as it's done
			this.isAhead = true;
			Dispatcher.UIThread.Post(this.Tell, DispatcherPriority.Input);
		}
		else if (!this.isAhead && (change.Property == TextBox.SelectionStartProperty || change.Property == TextBox.SelectionEndProperty || change.Property == TextBox.CaretIndexProperty))
		{
			this.Typing.Select(this.SelectionStart, this.SelectionEnd);
		}
	}

	/// <inheritdoc/>
	protected override void OnTextInput(TextInputEventArgs e)
	{
		base.OnTextInput(e);
		this.Tell();
	}

	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		this.Tell();
	}

	/// <summary>
	/// Pastes in place of Avalonia's own, which doesn't say when it's done.
	/// </summary>
	/// <param name="sender">The text box.</param>
	/// <param name="e">The paste, which this handles.</param>
	private void OnPasting(object? sender, RoutedEventArgs e)
	{
		e.Handled = true;
		this.Pasting = this.PasteAsync();
	}

	/// <summary>
	/// Puts the clipboard's text in, unless typing has finished by the time it's there.
	/// </summary>
	/// <returns>A task that ends when it's in.</returns>
	private async Task PasteAsync()
	{
		if (TopLevel.GetTopLevel(this)?.Clipboard is not IClipboard clipboard)
		{
			return;
		}

		string? text;

		try
		{
			text = await clipboard.TryGetTextAsync().ConfigureAwait(true);
		}
		catch (TimeoutException)
		{
			// Another program has the clipboard, and nothing is pasted, as in any text box
			return;
		}

		if (string.IsNullOrEmpty(text))
		{
			return;
		}

		if (this.Typing.IsFinished)
		{
			this.Typing.MissPaste();

			return;
		}

		this.SelectedText = text;
		this.Tell();
	}

	/// <summary>
	/// Makes what the text box is drawn with: its words alone, as the page has its own space and colour around them.
	/// </summary>
	/// <param name="names">Where its parts are named, for the text box to find them.</param>
	/// <returns>What's drawn.</returns>
	private ScrollViewer Make(INameScope names)
	{
		this.presenter = new TypingPresenter(this)
		{
			Name                                 = "PART_TextPresenter",
			CaretBrush                           = Brushes.Black,
			SelectionBrush                       = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0x66, 0x1E, 0x88, 0xE5)),
			[!TextPresenter.TextProperty]           = this[!TextBox.TextProperty],
			[!TextPresenter.CaretIndexProperty]     = this[!TextBox.CaretIndexProperty],
			[!TextPresenter.SelectionStartProperty] = this[!TextBox.SelectionStartProperty],
			[!TextPresenter.SelectionEndProperty]   = this[!TextBox.SelectionEndProperty],
			[!TextPresenter.TextAlignmentProperty]  = this[!TextBox.TextAlignmentProperty],
			[!TextPresenter.TextWrappingProperty]   = this[!TextBox.TextWrappingProperty]
		};

		names.Register(this.presenter.Name, this.presenter);

		ScrollViewer scroller = new ScrollViewer
		{
			Name                          = "PART_ScrollViewer",
			Content                       = this.presenter,
			HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility   = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
		};

		names.Register(scroller.Name, scroller);

		return scroller;
	}
}
