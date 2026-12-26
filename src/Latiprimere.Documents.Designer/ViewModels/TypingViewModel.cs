using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A text being typed in on the pages (ADR 0081 as amended on 2026-12-26, step 5): its words and their styles, what's
/// selected, the bar that styles it, the model's properties offered after <c>{{</c>, and undo of its own while it lasts.
/// </summary>
internal sealed partial class TypingViewModel : ObservableObject
{
	/// <summary>The text and its styles, with where it is, in the document.</summary>
	private readonly TypingTarget target;

	/// <summary>What was typed before, to undo.</summary>
	private readonly Stack<TypedState> undo = new Stack<TypedState>();

	/// <summary>What was undone, to redo.</summary>
	private readonly Stack<TypedState> redo = new Stack<TypedState>();

	/// <summary>The style chosen for what's typed next, with nothing selected.</summary>
	private (TextStyle? Style, bool IsSet) next;

	/// <summary>Where one letter after another is being typed or deleted, which are undone together.</summary>
	private (bool Deleting, int At)? run;

	/// <summary>Where the braces are whose list was closed with Esc.</summary>
	private int? dismissed;

	/// <summary>The text as the bar is changing it, or its next style.</summary>
	private (TypedText Text, TextStyle? Next) staged;

	/// <summary>
	/// Initialises a new instance of the <see cref="TypingViewModel"/> class.
	/// </summary>
	/// <param name="target">The text, and what it's typed into.</param>
	/// <param name="copy">Which text it is on the pages.</param>
	/// <param name="start">Where typing starts.</param>
	/// <param name="at">The page and the point on it that was clicked, for <see cref="TypingStart.Point"/>.</param>
	public TypingViewModel(TypingTarget target, TypedCopy copy, TypingStart start, (int Page, double X, double Y)? at)
	{
		ArgumentNullException.ThrowIfNull(target);
		ArgumentNullException.ThrowIfNull(copy);

		this.target = target;
		this.Copy = copy;
		this.Start = start;
		this.At = at;
		TypedText text = target.Text;
		this.State = new TypedState(text, start == TypingStart.All ? 0 : text.Text.Length, text.Text.Length);

		IReadOnlyList<DesignProperty> properties = this.StyleProperties();
		this.Bar = properties.Select(property => target.Editor(property, this.ChangeStyle)).ToList();
		this.ShowBar();
	}

	/// <summary>Raised when the text or its styles change other than by what's typed in the text box, which then shows
	/// them.</summary>
	public event EventHandler? Changed;

	/// <summary>Gets which text it is on the pages.</summary>
	public TypedCopy Copy { get; }

	/// <summary>Gets where typing starts.</summary>
	public TypingStart Start { get; }

	/// <summary>Gets the page and the point on it that was clicked, or <see langword="null"/>.</summary>
	public (int Page, double X, double Y)? At { get; }

	/// <summary>Gets a value indicating whether typing in this text has finished, after which nothing more is put in
	/// it.</summary>
	public bool IsFinished { get; private set; }

	/// <summary>Gets the text and what's selected in it.</summary>
	public TypedState State { get; private set; }

	/// <summary>Gets the text and its styles.</summary>
	public TypedText Text
	{
		get
		{
			return this.State.Text;
		}
	}

	/// <summary>Gets the style around the text, which its characters have where they've none of their own.</summary>
	public TextStyle Around
	{
		get
		{
			return this.target.Around;
		}
	}

	/// <summary>Gets how the text's lines are aligned.</summary>
	public TextAlignment Alignment
	{
		get
		{
			return this.target.Alignment;
		}
	}

	/// <summary>Gets the style's properties that the bar shows, for what's selected.</summary>
	public IReadOnlyList<PropertyEditorViewModel> Bar { get; }

	/// <summary>Gets the bar's font.</summary>
	public FontPropertyEditorViewModel Font
	{
		get
		{
			return this.Editor<FontPropertyEditorViewModel>(DesignerStrings.PropertyFont);
		}
	}

	/// <summary>Gets the bar's size.</summary>
	public NumberPropertyEditorViewModel Size
	{
		get
		{
			return this.Editor<NumberPropertyEditorViewModel>(DesignerStrings.PropertySize);
		}
	}

	/// <summary>Gets the bar's colour.</summary>
	public ColorPropertyEditorViewModel Color
	{
		get
		{
			return this.Editor<ColorPropertyEditorViewModel>(DesignerStrings.PropertyColor);
		}
	}

	/// <summary>Gets whether it's bold.</summary>
	public BooleanPropertyEditorViewModel Bold
	{
		get
		{
			return this.Editor<BooleanPropertyEditorViewModel>(DesignerStrings.PropertyBold);
		}
	}

	/// <summary>Gets whether it's italic.</summary>
	public BooleanPropertyEditorViewModel Italic
	{
		get
		{
			return this.Editor<BooleanPropertyEditorViewModel>(DesignerStrings.PropertyItalic);
		}
	}

	/// <summary>Gets whether it's underlined.</summary>
	public BooleanPropertyEditorViewModel Underline
	{
		get
		{
			return this.Editor<BooleanPropertyEditorViewModel>(DesignerStrings.PropertyUnderline);
		}
	}

	/// <summary>Gets the model's properties, and the page numbers, that fit what's typed after <c>{{</c>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasSuggestions))]
	public partial IReadOnlyList<PathOption> Suggestions { get; private set; } = [];

	/// <summary>Gets or sets which of them is chosen, for Enter or Tab.</summary>
	[ObservableProperty]
	public partial int SelectedSuggestion { get; set; }

	/// <summary>Gets a value indicating whether there are any.</summary>
	public bool HasSuggestions
	{
		get
		{
			return this.Suggestions.Count > 0;
		}
	}

	/// <summary>Gets the first character selected, and how many are.</summary>
	private (int Start, int Length) Selected
	{
		get
		{
			return (Math.Min(this.State.Anchor, this.State.Caret), Math.Abs(this.State.Caret - this.State.Anchor));
		}
	}

	/// <summary>
	/// Takes over what was typed, pasted or deleted in the text box. What's new takes the style chosen for it, or that
	/// of what it replaces, or else that of the character before it.
	/// </summary>
	/// <param name="text">The text box's text.</param>
	/// <param name="caret">Its caret, after the edit.</param>
	/// <returns>Whether it was taken over as it is; if not, <see cref="State"/> is what the text box is to show.</returns>
	public bool Edited(string text, int caret)
	{
		ArgumentNullException.ThrowIfNull(text);

		string written = text.ReplaceLineEndings("\n");
		caret = text[..Math.Clamp(caret, 0, text.Length)].ReplaceLineEndings("\n").Length;
		TypedText old = this.Text;
		(int from, int selected) = this.Selected;

		// Where the edit was is known from the selection and the caret; the words alone don't tell, as one of two equal
		// letters may be bold
		int most = Math.Min(Math.Min(from, caret), Math.Min(written.Length, old.Text.Length));
		int start = written.AsSpan(0, most).CommonPrefixLength(old.Text);
		int end = 0;

		while (end < Math.Min(written.Length - start, old.Text.Length - Math.Max(start, from + selected)) && written[^(end + 1)] == old.Text[^(end + 1)])
		{
			end++;
		}

		int removed = old.Text.Length - start - end;
		string inserted = written[start..^end];

		if (removed == 0 && inserted.Length == 0)
		{
			this.Select(caret, caret);

			return written == text;
		}

		TextStyle? style = this.next.IsSet ? this.next.Style : removed > 0 ? old.Stretches(start, 1)[0].Style : old.StyleAt(start);
		bool joins = this.Joins(old, start, removed, inserted);

		if (!this.Apply(new TypedState(old.Replaced(start, removed, inserted, style), caret, caret), joins))
		{
			return false;
		}

		this.run = inserted.Length == 0 ? (true, start) : (false, start + inserted.Length);
		this.Suggest(isTyped: true);

		return written == text;
	}

	/// <summary>
	/// Notes what's selected in the text box, which the bar then shows and styles.
	/// </summary>
	/// <param name="anchor">Where the selection starts.</param>
	/// <param name="caret">Where it ends, with the caret.</param>
	public void Select(int anchor, int caret)
	{
		if (anchor == this.State.Anchor && caret == this.State.Caret)
		{
			return;
		}

		this.State = this.State with { Anchor = anchor, Caret = caret };
		this.next = default;
		this.run = null;
		this.ShowBar();
		this.Suggest(isTyped: false);
	}

	/// <summary>
	/// Turns bold, italic or underline on for what's selected, or off when all of it has it.
	/// </summary>
	/// <param name="style">Which.</param>
	public static void Toggle(BooleanPropertyEditorViewModel style)
	{
		ArgumentNullException.ThrowIfNull(style);

		style.Value = style.Value != true;
	}

	/// <summary>
	/// Notes that typing in this text has finished.
	/// </summary>
	public void Finish()
	{
		this.IsFinished = true;
	}

	/// <summary>
	/// Says that what was pasted came after typing had finished.
	/// </summary>
	public void MissPaste()
	{
		this.target.Say(DesignerStrings.TypingPasteMissed);
	}

	/// <summary>
	/// Undoes what was typed or styled last.
	/// </summary>
	public void Undo()
	{
		this.GoBack(this.undo, this.redo);
	}

	/// <summary>
	/// Does again what was undone last.
	/// </summary>
	public void Redo()
	{
		this.GoBack(this.redo, this.undo);
	}

	/// <summary>
	/// Goes to the next or the previous of the properties offered, round to the other end.
	/// </summary>
	/// <param name="by">How many, down.</param>
	public void StepSuggestion(int by)
	{
		if (this.HasSuggestions)
		{
			this.SelectedSuggestion = (((this.SelectedSuggestion + by) % this.Suggestions.Count) + this.Suggestions.Count) % this.Suggestions.Count;
			this.SaySuggestion();
		}
	}

	/// <summary>
	/// Closes the list of properties until other braces are typed.
	/// </summary>
	public void DismissSuggestions()
	{
		this.dismissed = this.OpenBraces();
		this.CloseSuggestions();
	}

	/// <summary>
	/// Puts the chosen property in the text, in place of the braces and what's typed after them.
	/// </summary>
	public void UseSuggestion()
	{
		if (this.Suggestions.ElementAtOrDefault(this.SelectedSuggestion) is not PathOption option || this.OpenBraces() is not int open)
		{
			return;
		}

		string text = this.Text.Text;
		int end = this.State.Caret;

		while (end < text.Length && text[end] is not ('{' or '}') && !char.IsWhiteSpace(text[end]))
		{
			end++;
		}

		// The rest of a placeholder being changed goes with it, but not what only follows the braces
		end = string.CompareOrdinal(text, end, "}}", 0, 2) == 0 ? end + 2 : this.State.Caret;
		int caret = open + option.Text.Length;
		TypedState changed = new TypedState(this.Text.Replaced(open, end - open, option.Text, this.Text.Stretches(open, 1)[0].Style), caret, caret);
		this.CloseSuggestions();

		if (this.Apply(changed, joins: false))
		{
			this.run = null;
			this.Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>
	/// Goes to a state kept.
	/// </summary>
	/// <param name="from">Where it's kept.</param>
	/// <param name="to">Where the state now is kept, to come back.</param>
	private void GoBack(Stack<TypedState> from, Stack<TypedState> to)
	{
		if (from.Count == 0)
		{
			return;
		}

		TypedState now = this.State;
		TypedState then = from.Pop();

		if (this.target.Apply(then.Text) is not null)
		{
			return;
		}

		to.Push(now);
		this.State = then;
		this.next = default;
		this.run = null;
		this.CloseSuggestions();
		this.ShowBar();
		this.Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Puts a change in the document, and keeps the state before it.
	/// </summary>
	/// <param name="changed">The text after it, and its selection.</param>
	/// <param name="joins">Whether it goes on from the last one, to be undone with it.</param>
	/// <returns>Whether it was made; if not, the status line says why.</returns>
	private bool Apply(TypedState changed, bool joins)
	{
		if (this.target.Apply(changed.Text) is not null)
		{
			return false;
		}

		if (!joins)
		{
			this.undo.Push(this.State);
		}

		this.redo.Clear();
		this.State = changed;
		this.next = default;
		this.ShowBar();

		return true;
	}

	/// <summary>
	/// Gets whether a letter typed or deleted goes on from the one before: next to it, in the same word.
	/// </summary>
	/// <param name="old">The text before it.</param>
	/// <param name="start">Where it is.</param>
	/// <param name="removed">How many characters are taken out.</param>
	/// <param name="inserted">What's put in.</param>
	/// <returns>Whether it does.</returns>
	private bool Joins(TypedText old, int start, int removed, string inserted)
	{
		return this.run is (bool deleting, int at)
			&& (deleting
				? inserted.Length == 0 && removed <= 2 && (start == at || start + removed == at)
				: removed == 0 && start == at && inserted.Length <= 2 && (char.IsWhiteSpace(inserted[0]) || start == 0 || !char.IsWhiteSpace(old.Text[start - 1])));
	}

	/// <summary>
	/// Finds the braces being typed in at the caret, not yet closed.
	/// </summary>
	/// <returns>Where they are, or <see langword="null"/> when there are none.</returns>
	private int? OpenBraces()
	{
		return this.Selected.Length > 0 ? null : TextRuns.OpenBraces(this.Text.Text[..this.State.Caret]);
	}

	/// <summary>
	/// Offers the model's properties that fit what's typed after <c>{{</c>: those that begin with it first, then those
	/// with it anywhere.
	/// </summary>
	/// <param name="isTyped">Whether something was typed; the list doesn't open as the caret only moves.</param>
	private void Suggest(bool isTyped)
	{
		if (this.OpenBraces() is not int open)
		{
			this.dismissed = null;
			this.CloseSuggestions();

			return;
		}

		if (open == this.dismissed || (!isTyped && !this.HasSuggestions))
		{
			return;
		}

		string typed = this.Text.Text[(open + 2)..this.State.Caret].Trim();

		List<PathOption> fitting = this.target.Paths()
			.Append(new PathOption(TextRuns.Page, DesignerStrings.TypingPageNumber))
			.Append(new PathOption(TextRuns.Pages, DesignerStrings.TypingPageCount))
			.Where(option => option.Text.Contains(typed, StringComparison.OrdinalIgnoreCase) || option.Description.Contains(typed, StringComparison.CurrentCultureIgnoreCase))
			.OrderBy(option => !option.Text.AsSpan(2).StartsWith(typed, StringComparison.OrdinalIgnoreCase))
			.ToList();

		if (!fitting.SequenceEqual(this.Suggestions))
		{
			bool hadAny = this.HasSuggestions;
			this.Suggestions = fitting;
			this.SelectedSuggestion = 0;

			if (this.HasSuggestions)
			{
				this.SaySuggestion();
			}
			else if (hadAny)
			{
				this.target.Say(DesignerStrings.TypingStarted);
			}
		}
	}

	/// <summary>
	/// Closes the list of properties, and says how typing goes on.
	/// </summary>
	private void CloseSuggestions()
	{
		if (this.HasSuggestions)
		{
			this.Suggestions = [];
			this.target.Say(DesignerStrings.TypingStarted);
		}
	}

	/// <summary>
	/// Says which of the properties offered is chosen, and of how many: the focus stays in the text, so a screen reader
	/// doesn't read the list itself (ADR 0081, D12).
	/// </summary>
	private void SaySuggestion()
	{
		this.target.Say(DesignerStrings.FormatTypingSuggestion(this.Suggestions[this.SelectedSuggestion].Description, this.SelectedSuggestion + 1, this.Suggestions.Count));
	}

	/// <summary>
	/// Shows the style of what's selected, or of what's typed next, in the bar.
	/// </summary>
	private void ShowBar()
	{
		IReadOnlyList<DesignProperty> properties = this.StyleProperties();

		for (int index = 0; index < this.Bar.Count; index++)
		{
			this.Bar[index].EditInstead(properties[index], this.ChangeStyle);
			this.Bar[index].Refresh(this.target.Document());
		}
	}

	/// <summary>
	/// Gets the style's properties for what's selected, read from and written to the text rather than the document,
	/// where a placeholder half typed is written another way.
	/// </summary>
	/// <returns>The properties.</returns>
	private IReadOnlyList<DesignProperty> StyleProperties()
	{
		(int start, int length) = this.Text.Whole(this.Selected.Start, this.Selected.Length);

		if (length == 0)
		{
			return TextStyleProperties.For(
				DesignerStrings.GroupTextStyle,
				_ => this.NextStyle(),
				(document, change) =>
				{
					this.staged = (this.Text.Text.Length == 0 ? this.staged.Text.Restyled(0, 0, change, this.Around) : this.staged.Text, change(this.NextStyle()));

					return document;
				});
		}

		return SharedProperties.Together(this.target.Document(), this.Text.Stretches(start, length).Select(stretch => TextStyleProperties.For(
			DesignerStrings.GroupTextStyle,
			_ => this.Text.Stretches(stretch.Start, 1)[0].Style ?? this.Around,
			(document, change) =>
			{
				this.staged = (this.staged.Text.Restyled(stretch.Start, stretch.Length, change, this.Around), null);

				return document;
			})));
	}

	/// <summary>
	/// Gets the style of what's typed next.
	/// </summary>
	/// <returns>The style.</returns>
	private TextStyle NextStyle()
	{
		return (this.next.IsSet ? this.next.Style : this.Text.StyleAt(this.Selected.Start)) ?? this.Around;
	}

	/// <summary>
	/// Makes a change from the bar: to what's selected, or, with nothing selected, to what's typed next.
	/// </summary>
	/// <param name="edit">The change, as an editor makes it.</param>
	/// <returns>Why it was refused, or <see langword="null"/>.</returns>
	private string? ChangeStyle(Func<DesignDocument, DesignDocument> edit)
	{
		this.staged = (this.Text, null);

		try
		{
			edit(this.target.Document());
		}
		catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException)
		{
			return string.Format(CultureInfo.CurrentCulture, DesignerStrings.ChangeRefused, exception.Message);
		}

		if (this.Selected.Length == 0 && this.Text.Text.Length > 0)
		{
			this.next = (this.staged.Next, true);
			this.ShowBar();

			return null;
		}

		if (!this.staged.Text.IsSameAs(this.Text))
		{
			if (this.target.Apply(this.staged.Text) is string why)
			{
				return why;
			}

			this.undo.Push(this.State);
			this.redo.Clear();
			this.State = this.State with { Text = this.staged.Text };
			this.run = null;
			this.ShowBar();
			this.Changed?.Invoke(this, EventArgs.Empty);
		}

		return null;
	}

	/// <summary>
	/// Finds one of the bar's properties.
	/// </summary>
	/// <typeparam name="T">Its editor.</typeparam>
	/// <param name="name">Its name.</param>
	/// <returns>The editor.</returns>
	private T Editor<T>(string name)
		where T : PropertyEditorViewModel
	{
		return this.Bar.OfType<T>().First(editor => editor.Name == name);
	}
}
