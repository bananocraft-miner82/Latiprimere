using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// Choosing several elements, and editing them together (ADR 0081 as amended on 2026-12-26). The one chosen last is
/// <see cref="SelectedNode"/>, as when it's the only one; the others are kept beside it. Only elements are chosen
/// together, never a table's rows, columns or cells, and never one inside another.
/// </summary>
internal sealed partial class DocumentDesignerViewModel
{
	/// <summary>How far a placed copy is moved, so that it isn't exactly on what it's a copy of.</summary>
	private static readonly Length CopyShift = Length.FromMillimeters(5);

	/// <summary>The elements chosen besides the one chosen last.</summary>
	private List<ElementPath> others = [];

	/// <summary>Where a range chosen in the outline started, or <see langword="null"/> when it starts at what's chosen.</summary>
	private ElementPath? rangeStart;

	/// <summary>Whether what's chosen is being set with its others, so they aren't let go.</summary>
	private bool isChoosingSeveral;

	/// <summary>What the status line was last given about how many are chosen, to take away when it no longer holds.</summary>
	private string? saidChosen;

	/// <summary>Raised when which elements are chosen may have changed, for the outline to show them.</summary>
	public event EventHandler? ChosenChanged;

	/// <summary>Gets a value indicating whether more than one element is chosen.</summary>
	public bool AreSeveralChosen
	{
		get
		{
			return this.others.Count > 0;
		}
	}

	/// <summary>Gets how many elements are chosen, in words, or <see langword="null"/> when there's one or none.</summary>
	public string? SeveralText
	{
		get
		{
			return this.AreSeveralChosen ? DesignerStrings.FormatSeveralChosen(this.others.Count + 1) : null;
		}
	}

	/// <summary>Gets the chosen elements, in the document's order: none when something else is chosen.</summary>
	public IReadOnlyList<ElementPath> ChosenElements
	{
		get
		{
			return this.ChosenTarget is { Kind: OutlineTargetKind.Element, Path: ElementPath path } ? ManyElements.Independent(this.others.Append(path)) : [];
		}
	}

	/// <summary>Gets the outline's items of what's chosen, the one chosen last first.</summary>
	public IReadOnlyList<OutlineNodeViewModel> ChosenNodes
	{
		get
		{
			return this.SelectedNode is not OutlineNodeViewModel node ? []
				: [node, .. this.others.Select(path => this.root.Find(OutlineTarget.Element(path))).OfType<OutlineNodeViewModel>()];
		}
	}

	/// <summary>
	/// Adds an element to what's chosen, or takes it out if it's chosen. Elements inside it, and one it's inside,
	/// are taken out for it.
	/// </summary>
	/// <param name="path">The element.</param>
	public void Toggle(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		path = Decorations.ElementOf(this.Document, path);
		List<ElementPath> chosen = this.ChosenToAddTo();

		if (chosen.Contains(path))
		{
			// Those left keep the one chosen last, if it's one of them; taking out the only one leaves the document
			List<ElementPath> left = chosen.Where(other => !other.Equals(path)).ToList();

			if (left.Count == 0)
			{
				this.ChooseTarget(OutlineTarget.Document);
			}
			else
			{
				this.ChooseSeveral(left, left.Contains(this.ChosenTarget.Path!) ? this.ChosenTarget.Path! : left[^1]);
			}

			return;
		}

		this.ChooseSeveral([.. chosen.Where(other => !EditCommands.IsWithin(other, path) && !EditCommands.IsWithin(path, other)), path], path);
		this.rangeStart = path;
	}

	/// <summary>
	/// Chooses elements, as a rectangle dragged on the pages does.
	/// </summary>
	/// <param name="paths">The elements. With none, what's chosen stays so.</param>
	/// <param name="add">Whether they're added to those chosen, rather than chosen instead.</param>
	public void ChooseAll(IReadOnlyList<ElementPath> paths, bool add)
	{
		ArgumentNullException.ThrowIfNull(paths);

		if (paths.Count > 0)
		{
			IEnumerable<ElementPath> all = add ? this.ChosenToAddTo().Concat(paths) : paths;
			IReadOnlyList<ElementPath> chosen = ManyElements.Independent(all.Select(path => Decorations.ElementOf(this.Document, path)));
			this.ChooseSeveral(chosen, chosen[^1]);
		}
	}

	/// <summary>
	/// Chooses everything in one panel between where a range started and an element, as Shift and a click do in a
	/// list. An element of another panel is added to what's chosen instead.
	/// </summary>
	/// <param name="path">The element.</param>
	public void ChooseTo(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		path = Decorations.ElementOf(this.Document, path);
		ElementPath? from = this.rangeStart ?? (this.ChosenTarget.Kind == OutlineTargetKind.Element ? this.ChosenTarget.Path : null);

		if (from is null || this.PlaceInPanel(from) is not (ElementPath panel, int start) || this.PlaceInPanel(path) is not (ElementPath other, int end) || !other.Equals(panel))
		{
			if (!this.ChosenElements.Contains(path))
			{
				this.Toggle(path);
			}

			return;
		}

		List<ElementPath> between = Enumerable.Range(Math.Min(start, end), Math.Abs(end - start) + 1).Select(index => Decorations.ElementOf(this.Document, panel.Child(index))).ToList();
		this.ChooseSeveral(between, path);
		this.rangeStart = from;
	}

	/// <summary>
	/// Takes a range chosen in the outline one element further, or back, in its panel.
	/// </summary>
	/// <param name="by">1 for the next element, -1 for the one before.</param>
	/// <returns>Whether an element of a panel is chosen, so there was a range to take further, even at its end.</returns>
	public bool StepRange(int by)
	{
		if (this.ChosenTarget is not { Kind: OutlineTargetKind.Element, Path: ElementPath last } || this.PlaceInPanel(last) is not (ElementPath panel, int index))
		{
			return false;
		}

		if (index + by >= 0 && index + by < ElementTree.Children(this.Document.Get(panel)).Count)
		{
			this.ChooseTo(panel.Child(index + by));
		}

		return true;
	}

	/// <summary>
	/// Finds what a press with Ctrl or Shift on the pages adds or takes out: a chosen element the pointer is in, or
	/// else what a click there chooses. With a panel or a table chosen last, the one beside it that the pointer is in
	/// is meant, rather than what's in it.
	/// </summary>
	/// <param name="innermost">The innermost element under the pointer.</param>
	/// <returns>The element, or <see langword="null"/> for a part's top panel, or what holds a chosen element.</returns>
	public ElementPath? ToAdd(ElementPath innermost)
	{
		ArgumentNullException.ThrowIfNull(innermost);

		ElementPath path = Decorations.ElementOf(this.Document, innermost);
		List<ElementPath> chosen = this.ChosenToAddTo();

		if (chosen.FirstOrDefault(other => EditCommands.IsWithin(path, other)) is ElementPath inside)
		{
			return inside;
		}

		if (chosen.Count > 0 && this.ChosenTarget.Path is ElementPath last && this.Document.Get(last) is PanelElement or TableElement
			&& this.PlaceInPanel(last) is (ElementPath panel, _) && EditCommands.IsWithin(path, panel) && path.Indexes.Length > panel.Indexes.Length)
		{
			path = Decorations.ElementOf(this.Document, panel.Child(path.Indexes[panel.Indexes.Length]));
		}

		return this.IsPart(path) || chosen.Any(other => EditCommands.IsWithin(other, path)) ? null : path;
	}

	/// <summary>
	/// Gets a value indicating whether an element is the top panel of a part, such as the content, whose blank space
	/// is the page's.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <returns>Whether it is.</returns>
	public bool IsPart(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		return EditCommands.Wrapped(this.Document, path).IsRoot && this.Document.Get(Decorations.ElementOf(this.Document, path)) is PanelElement;
	}

	/// <summary>
	/// Chooses everything in the panel that holds what's chosen, or in the chosen part.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanChooseAll))]
	private void ChooseAll()
	{
		if (this.PanelToChoose() is ElementPath panel)
		{
			List<ElementPath> all = Enumerable.Range(0, ElementTree.Children(this.Document.Get(panel)).Count).Select(index => Decorations.ElementOf(this.Document, panel.Child(index))).ToList();
			this.ChooseSeveral(all, all[^1]);
		}
	}

	/// <summary>Gets a value indicating whether there's a panel to choose everything in.</summary>
	/// <returns>Whether there is.</returns>
	private bool CanChooseAll()
	{
		return this.PanelToChoose() is not null;
	}

	/// <summary>
	/// Finds the panel <see cref="ChooseAll()"/> chooses everything in: the one that holds what's chosen; a part's top
	/// panel when that's chosen; and the content's when the document is.
	/// </summary>
	/// <returns>The panel, or <see langword="null"/> when there's none, or nothing in it.</returns>
	private ElementPath? PanelToChoose()
	{
		OutlineTarget target = this.ChosenTarget;
		ElementPath? panel = target.Kind switch
		{
			OutlineTargetKind.Document => Decorations.ElementOf(this.Document, ElementPath.Root(DesignPart.Content)),
			OutlineTargetKind.Element  => this.PlaceInPanel(target.Path!) is (ElementPath holder, _) ? holder : this.IsPart(target.Path!) ? target.Path : null,
			_                          => null
		};

		return panel is not null && this.Document.Get(panel) is PanelElement { Items.Count: > 0 } ? panel : null;
	}

	/// <summary>
	/// Finds the panel an element is in, and where.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <returns>The panel and the element's index in it, or <see langword="null"/> when it's in none.</returns>
	private (ElementPath Panel, int Index)? PlaceInPanel(ElementPath path)
	{
		ElementPath wrapped = EditCommands.Wrapped(this.Document, path);

		return !wrapped.IsRoot && EditCommands.IsList(this.Document.Get(wrapped.Parent())) ? (wrapped.Parent(), wrapped.Indexes[^1]) : null;
	}

	/// <summary>
	/// Gets the chosen elements others can be added to. A part's top panel, which a click on blank space chooses,
	/// isn't one: everything else is in it.
	/// </summary>
	/// <returns>The elements.</returns>
	private List<ElementPath> ChosenToAddTo()
	{
		return this.ChosenElements.Where(path => !this.IsPart(path)).ToList();
	}

	/// <summary>
	/// Finds what holds all the chosen elements: the innermost panel or table they're all in, or the document when
	/// they're in different parts.
	/// </summary>
	/// <returns>What to choose.</returns>
	private OutlineTarget HolderOfSeveral()
	{
		IReadOnlyList<ElementPath> chosen = this.ChosenElements;
		ElementPath first = EditCommands.Wrapped(this.Document, chosen[0]);

		for (ElementPath at = first; !at.IsRoot;)
		{
			at = at.Parent();

			// A decoration isn't chosen: what it's around is
			if (this.Document.Get(at) is not DecorationElement && chosen.All(path => EditCommands.IsWithin(path, at)))
			{
				return OutlineTarget.Element(at);
			}
		}

		return OutlineTarget.Document;
	}

	/// <summary>
	/// Chooses elements together.
	/// </summary>
	/// <param name="paths">The elements, none inside another.</param>
	/// <param name="last">The one chosen last.</param>
	private void ChooseSeveral(IReadOnlyList<ElementPath> paths, ElementPath last)
	{
		foreach (ElementPath path in paths)
		{
			this.root.Reveal(OutlineTarget.Element(path));
		}

		if (this.root.Find(OutlineTarget.Element(last)) is not OutlineNodeViewModel node)
		{
			return;
		}

		this.others = paths.Where(path => !path.Equals(last)).ToList();
		this.rangeStart = null;

		if (ReferenceEquals(node, this.SelectedNode))
		{
			this.ShowProperties(node, keep: false);
			this.UpdateCommands();
		}
		else
		{
			this.SelectWithOthers(node);
		}

		this.TellChosen(say: true);
	}

	/// <summary>
	/// Makes an item the one chosen last, keeping the others chosen with it.
	/// </summary>
	/// <param name="node">The item.</param>
	private void SelectWithOthers(OutlineNodeViewModel node)
	{
		this.isChoosingSeveral = true;

		try
		{
			this.SelectedNode = node;
		}
		finally
		{
			this.isChoosingSeveral = false;
		}
	}

	/// <summary>
	/// Tells the outline and the panels which elements are chosen.
	/// </summary>
	/// <param name="say">Whether the status line says how many, as when they've just been chosen, rather than what an
	/// edit has to say.</param>
	private void TellChosen(bool say)
	{
		this.OnPropertyChanged(nameof(this.AreSeveralChosen));
		this.OnPropertyChanged(nameof(this.SeveralText));

		if (say && this.SeveralText is string text)
		{
			this.Canvas.Status = text;
			this.saidChosen = text;
		}
		else if (!this.AreSeveralChosen && this.saidChosen is not null)
		{
			if (this.Canvas.Status == this.saidChosen)
			{
				this.Canvas.Status = null;
			}

			this.saidChosen = null;
		}

		this.ChosenChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Gets the document as it is, with what's chosen in it.
	/// </summary>
	/// <returns>Them.</returns>
	private EditResult Now()
	{
		return new EditResult(this.Document, this.ChosenTarget) { Others = this.others };
	}

	/// <summary>
	/// Gets the other elements an edit left chosen, as they're shown: elements, not their decorations.
	/// </summary>
	/// <param name="state">What the edit made.</param>
	/// <param name="target">What's chosen last.</param>
	/// <returns>The others.</returns>
	private static List<ElementPath> OthersIn(EditResult state, OutlineTarget target)
	{
		return target is not { Kind: OutlineTargetKind.Element, Path: ElementPath last } ? []
			: state.Others
				.Where(path => OutlineTarget.Element(path).Exists(state.Document))
				.Select(path => Decorations.ElementOf(state.Document, path))
				.Where(path => !path.Equals(last))
				.ToList();
	}

	/// <summary>
	/// Gets the words for what's chosen: the element's name, or how many there are.
	/// </summary>
	/// <returns>The words.</returns>
	private string ChosenName()
	{
		return this.AreSeveralChosen ? DesignerStrings.FormatSeveralName(this.others.Count + 1) : DropPlaces.Label(this.Document.Get(this.ChosenTarget.Path!));
	}

	/// <summary>
	/// Gets what moves when an element is dragged: everything chosen, when it's one of several, or else only itself.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <returns>The elements, in order, as their decorations.</returns>
	private List<ElementPath> Moving(ElementPath path)
	{
		return this.MovedWith(path).Select(moved => EditCommands.Wrapped(this.Document, moved)).ToList();
	}

	/// <summary>
	/// Makes the edit that moves or copies an element, and everything chosen with it, to a place.
	/// </summary>
	/// <param name="path">The element dragged.</param>
	/// <param name="into">The container.</param>
	/// <param name="index">Where in it.</param>
	/// <param name="copy">Whether they're copied.</param>
	/// <returns>The edit.</returns>
	private Func<DesignDocument, EditResult> Carrying(ElementPath path, ElementPath into, int index, bool copy)
	{
		IReadOnlyList<ElementPath> moving = this.MovedWith(path);

		// In its own panel, one placed only changes the order they're drawn in
		if (Panels.IsPlaced(this.Document.Get(into)) && (copy || moving.Any(moved => this.PlaceInPanel(moved)?.Panel.Equals(into) != true)))
		{
			return document =>
			{
				Landing landing = new Landing(document, moving, path, into, index, copy, this.MeasuredPages());

				return landing.Put(landing.AtTopLeft());
			};
		}

		Length? room = moving.Any(moved => this.PlacedItem(moved) is not null) ? this.RoomIn(into, index) : null;

		return moving.Count > 1
			? document => ManyElements.MoveTo(document, moving, path, into, index, copy, room)
			: document => copy ? EditCommands.CopyTo(document, path, into, index, room) : EditCommands.Move(document, path, into, index, room);
	}

	/// <summary>
	/// Gets the elements moved when one is dragged: everything chosen, when it's one of several, or else only itself.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <returns>The elements, in order.</returns>
	private IReadOnlyList<ElementPath> MovedWith(ElementPath path)
	{
		IReadOnlyList<ElementPath> chosen = this.ChosenElements;

		return this.AreSeveralChosen && chosen.Contains(path) ? chosen : [path];
	}

	/// <summary>
	/// Finds how wide a place in a panel or a table's cell is.
	/// </summary>
	/// <param name="into">The panel or the table.</param>
	/// <param name="index">Where in it.</param>
	/// <returns>Its width, or <see langword="null"/> when it's on no page.</returns>
	private Length? RoomIn(ElementPath into, int index)
	{
		double padding = this.Document.Get(into) is TableElement table ? table.CellPadding.Horizontal.Points : 0;

		return DropFinder.Show(this.Document, this.MeasuredPages(), into, index) is CanvasDropTarget place ? Length.FromPoints(place.Container.Width - padding) : null;
	}

	/// <summary>
	/// Moves the chosen elements one place up or down in their panels.
	/// </summary>
	/// <param name="down">Whether down.</param>
	private void MoveChosen(bool down)
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => EditCommands.MoveBy(document, path, down ? 1 : -1));
		}
		else if (this.AreSeveralChosen)
		{
			this.Edit(document => ManyElements.MoveBy(document, this.ChosenElements, this.ChosenTarget.Path!, down));
		}
	}

	/// <summary>
	/// Makes copies moved a little from what they're copies of, or exactly on them where there's no room to move.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="edit">Makes the copies, given how far they move.</param>
	/// <returns>What the edit made.</returns>
	private EditResult WithShift(DesignDocument document, Func<Length, EditResult> edit)
	{
		EditResult result = edit(DocumentDesignerViewModel.CopyShift);

		// Only placed copies move
		return result.Selection.Path is ElementPath path && Panels.HoldsPlaced(result.Document, path) && this.LaysOut(document) && CanvasLayout.WhyNot(result.Document) is not null
			? edit(Length.Zero)
			: result;
	}

	/// <summary>Gets a value indicating whether one element or several are chosen.</summary>
	/// <returns>Whether they are.</returns>
	private bool AreElementsChosen()
	{
		return this.ChosenTarget.Kind == OutlineTargetKind.Element;
	}
}
