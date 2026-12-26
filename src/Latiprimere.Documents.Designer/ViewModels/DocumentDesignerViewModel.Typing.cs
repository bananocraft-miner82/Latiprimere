using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <content>
/// Typing on the pages (ADR 0081 as amended on 2026-12-26, step 5): what's typed goes in the document as it's typed, so
/// saving and the panels have it, and is one step to undo when it's finished.
/// </content>
internal sealed partial class DocumentDesignerViewModel
{
	/// <summary>The document and what was chosen before typing, with the text then, or <see langword="null"/>.</summary>
	private (EditResult State, TypedText Text, IReadOnlyList<TextRun> Runs)? beforeTyping;

	/// <summary>Whether an edit being made is what's typed.</summary>
	private bool isTyping;

	/// <summary>Whether what's typed has its step to undo already.</summary>
	private bool hasTyped;

	/// <summary>Raised when a barcode is opened, for its data to be typed in the properties panel.</summary>
	public event EventHandler? DataOpened;

	/// <summary>Gets the text being typed in on the pages, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial TypingViewModel? Typing { get; private set; }

	/// <inheritdoc/>
	public bool Open(ElementPath path, int copy, (int Page, double X, double Y)? at)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (!OutlineTarget.Element(path).Exists(this.Document))
		{
			return false;
		}

		ElementPath inner = Decorations.ElementOf(this.Document, path);

		switch (this.Document.Get(inner))
		{
			case TextElement:
				this.StartTyping(inner, at is null ? TypingStart.End : TypingStart.Point, copy, at);

				return true;

			case ImageElement:
				this.Choose(inner);
				_ = this.RunAsync(new ActionDesignProperty(DesignerStrings.GroupElement, DesignerStrings.ActionChooseImage, inner, DesignAction.ChooseImage, _ => true));

				return true;

			case BarcodeElement:
				this.Choose(inner);
				this.DataOpened?.Invoke(this, EventArgs.Empty);

				return true;

			default:
				return false;
		}
	}

	/// <summary>
	/// Opens the chosen element, as Enter on the pages and F2 do: a text to type in, a picture to choose or a barcode's
	/// data.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanOpenChosen))]
	private void OpenChosen()
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Open(path, 0, null);
		}
	}

	/// <summary>Gets a value indicating whether the chosen element can be opened.</summary>
	/// <returns>Whether it can.</returns>
	private bool CanOpenChosen()
	{
		return !this.AreSeveralChosen && this.ChosenElement is ElementPath path && this.Document.Get(Decorations.ElementOf(this.Document, path)) is TextElement or ImageElement or BarcodeElement;
	}

	/// <summary>
	/// Starts typing in a text on the pages, finishing any other.
	/// </summary>
	/// <param name="path">The text.</param>
	/// <param name="start">Where typing starts.</param>
	/// <param name="copy">Which of its copies on the pages it's typed in, from 0.</param>
	/// <param name="at">The page and the point on it that was clicked, for <see cref="TypingStart.Point"/>.</param>
	/// <returns>Whether it started; if not, the status line says why.</returns>
	public bool StartTyping(ElementPath path, TypingStart start, int copy = 0, (int Page, double X, double Y)? at = null)
	{
		ArgumentNullException.ThrowIfNull(path);

		this.FinishTyping();
		this.CancelPlacing();
		this.PutDown();
		this.Choose(path);

		TextElement text = (TextElement)this.Document.Get(path);

		if (!TextRuns.CanEdit(text.Runs))
		{
			this.Canvas.Status = DesignerStrings.TextNumberFormatted;

			return false;
		}

		TypedText typed = TypedText.Of(text.Runs);
		PathInput paths = new PathInput(TemplatePathUse.Text, OutlineTarget.Element(path), isPlaceholder: true);
		this.beforeTyping = (this.Now(), typed, text.Runs);
		this.hasTyped = false;

		TypingViewModel? own = null;

		own = new TypingViewModel(
			new TypingTarget(typed, this.Document.StyleAround(path), text.Alignment)
			{
				Document = () => this.Document,

				// Never what comes late from a text typed in before, such as the last of a paste
				Apply    = changed => ReferenceEquals(this.Typing, own) ? this.ApplyTyped(path, changed) : null,
				Paths    = () => ModelPaths.For(this.Document, this.model, paths),
				Say      = said => this.Canvas.Status = said,
				Editor   = this.Editor
			},
			new TypedCopy(path, copy, at?.Page),
			start,
			at);

		this.Typing = own;
		this.ShowOnCanvas();
		this.Canvas.Status = DesignerStrings.TypingStarted;

		return true;
	}

	/// <summary>
	/// Finishes typing, keeping what was typed.
	/// </summary>
	public void FinishTyping()
	{
		if (this.Typing is not TypingViewModel typing)
		{
			return;
		}

		typing.Finish();
		this.Typing = null;
		this.beforeTyping = null;
		this.ShowOnCanvas();
		this.Canvas.Status = null;
	}

	/// <summary>
	/// Goes to the next text in the document's order, or the one before, with its words selected, such as the next cell
	/// of a table. After the last, typing is finished.
	/// </summary>
	/// <param name="back">Whether it's the one before.</param>
	public void TypeInNext(bool back)
	{
		if (this.Typing is not TypingViewModel typing)
		{
			return;
		}

		// Filled, a text its condition leaves out isn't on the pages to be typed in
		HashSet<ElementPath> shown = this.Canvas.Pages.SelectMany(page => page.Boxes).Select(box => box.Path).ToHashSet();
		List<ElementPath> texts = DocumentDesignerViewModel.Parts
			.Where(part => this.Document.Root(part) is not null)
			.SelectMany(part => DocumentDesignerViewModel.TextsIn(this.Document.Root(part)!, ElementPath.Root(part)))
			.Where(path => path.Equals(typing.Copy.Path) || shown.Contains(path))
			.ToList();

		ElementPath? next = texts.ElementAtOrDefault(texts.IndexOf(typing.Copy.Path) + (back ? -1 : 1));
		this.FinishTyping();

		if (next is not null)
		{
			this.StartTyping(next, TypingStart.All);
		}
	}

	/// <summary>
	/// Finds the texts in an element that can be typed in, in the document's order.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="path">Its path.</param>
	/// <returns>Each text's path.</returns>
	private static IEnumerable<ElementPath> TextsIn(DocumentElement element, ElementPath path)
	{
		return element is TextElement text
			? TextRuns.CanEdit(text.Runs) ? [path] : []
			: ElementTree.Children(element).SelectMany((child, index) => DocumentDesignerViewModel.TextsIn(child, path.Child(index)));
	}

	/// <summary>
	/// Puts what's typed in the document: the first change is a step to undo, and those after it are part of it. Typed
	/// back to what it was, the document is as it was, with no step.
	/// </summary>
	/// <param name="path">The text.</param>
	/// <param name="typed">What it is now.</param>
	/// <returns>Why it was refused, which the status line says too, or <see langword="null"/>.</returns>
	private string? ApplyTyped(ElementPath path, TypedText typed)
	{
		if (this.beforeTyping is not { } before)
		{
			return null;
		}

		this.isTyping = true;

		try
		{
			if (typed.IsSameAs(before.Text))
			{
				if (this.hasTyped)
				{
					this.hasTyped = false;
					this.Show(this.history.TakeBack(), rebuild: false);
				}

				return null;
			}

			string? error = this.Apply(
				document => new EditResult(document.With(path, (TextElement)document.Get(path) with { Runs = typed.ToRuns(before.Runs) }), OutlineTarget.Element(path)),
				rebuild: false);

			// While the properties are listed, the status line says which is chosen
			if (error is not null || this.Typing?.HasSuggestions != true)
			{
				this.Canvas.Status = error ?? DesignerStrings.TypingStarted;
			}

			return error;
		}
		finally
		{
			this.isTyping = false;
		}
	}

	/// <summary>
	/// Shows the document on the canvas, with the text being typed in left to its text box.
	/// </summary>
	private void ShowOnCanvas()
	{
		this.Canvas.Show(new CanvasView(this.Document, this.model, this.IsFilled) { Typing = this.Typing?.Copy });
	}
}
