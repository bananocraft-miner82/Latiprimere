using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// An element's decorations read and written as its properties (ADR 0081, D7 as amended on 2026-12-20, decorations as
/// properties): the one place that knows the designer's order. A decoration given a value is added in its slot; one
/// left doing nothing is taken away; Repeat, When and Unless stay on the outermost.
/// </summary>
internal static class Decorations
{
	/// <summary>Stands in for a new decoration's content until it's put around what it decorates.</summary>
	public static readonly DocumentElement Nothing = new SpacerElement();

	/// <summary>
	/// Finds the element a path is in or at: itself, or what a decoration decorates, through any run of them.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The path, of an element or a decoration.</param>
	/// <returns>The element's path.</returns>
	public static ElementPath ElementOf(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		while (document.Get(path) is DecorationElement)
		{
			path = path.Child(0);
		}

		return path;
	}

	/// <summary>
	/// Reads the run of decorations around an element into its slots.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element, or a decoration around it.</param>
	/// <returns>The run.</returns>
	public static DecorationRun Read(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		ElementPath element = Decorations.ElementOf(document, path);
		ElementPath outermost = EditCommands.Wrapped(document, element);
		List<ElementPath> paths = new List<ElementPath>();

		for (ElementPath at = outermost; !at.Equals(element); at = at.Child(0))
		{
			paths.Add(at);
		}

		List<DecorationElement> run = paths.Select(at => (DecorationElement)document.Get(at)).ToList();
		Dictionary<DecorationSlot, ElementPath> slots = new Dictionary<DecorationSlot, ElementPath>();
		bool inOrder = true;
		int next = 0;

		for (int index = 0; index < run.Count && inOrder; index++)
		{
			// Padding is a margin when a border or a background is inside it, and a padding otherwise
			bool framed = run.Skip(index + 1).Any(inner => inner is BorderElement or BackgroundElement);
			DecorationSlot? slot = Decorations.SlotsFor(run[index], framed).Cast<DecorationSlot?>().FirstOrDefault(candidate => (int)candidate!.Value >= next);

			if (slot is DecorationSlot found)
			{
				slots[found] = paths[index];
				next = (int)found + 1;
			}
			else
			{
				inOrder = false;
			}
		}

		if (!inOrder)
		{
			// Each slot takes the decoration of its kind nearest the element; padding the padding, then the margin
			slots.Clear();

			for (int index = run.Count - 1; index >= 0; index--)
			{
				foreach (DecorationSlot slot in Decorations.SlotsFor(run[index], framed: false).Reverse())
				{
					if (slots.TryAdd(slot, paths[index]))
					{
						break;
					}
				}
			}
		}

		return new DecorationRun(element, outermost, paths, slots, inOrder);
	}

	/// <summary>
	/// Gets what a new decoration in a slot would go around: the decoration in the slot before it that's nearest it,
	/// or the run's outermost. In a run out of order, one of the outer slots, to the size, goes around the whole run,
	/// and one of the inner directly around the element.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element, or a decoration around it.</param>
	/// <param name="slot">The slot.</param>
	/// <returns>The path of what it would go around.</returns>
	public static ElementPath WhereNew(DesignDocument document, ElementPath path, DecorationSlot slot)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		DecorationRun run = Decorations.Read(document, path);

		return Decorations.WhereNew(run, slot);
	}

	/// <summary>
	/// Changes the decoration in a slot of an element's run: adding it in its place when there's none, changing it in
	/// place, or taking it away when the change gives none. The element stays chosen. Repeat, When and Unless stay on
	/// the outermost: a new outermost takes them from the old, and a decoration taken away gives its own to what it
	/// decorated.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element, or a decoration around it.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="change">Gives the decoration it's to have, from the one it has or <see langword="null"/>, or
	/// <see langword="null"/> for none. A new one's content is <see cref="Nothing"/>, and needn't be set.</param>
	/// <returns>The document, with the element chosen.</returns>
	/// <exception cref="InvalidOperationException">A decoration with conditions would be taken away from around
	/// something with conditions of its own.</exception>
	public static EditResult Set(DesignDocument document, ElementPath path, DecorationSlot slot, Func<DecorationElement?, DecorationElement?> change)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(change);

		DecorationRun run = Decorations.Read(document, path);
		DocumentElement element = document.Get(run.Element);
		DesignDocument changed;

		if (run[slot] is ElementPath at)
		{
			DecorationElement old = (DecorationElement)document.Get(at);

			if (change(old) is DecorationElement kept)
			{
				changed = document.With(at, Decorations.WithConditionsOf(kept with { Content = old.Content }, old));
			}
			else if (!Decorations.HasConditions(old))
			{
				changed = document.With(at, old.Content);
			}
			else if (!Decorations.HasConditions(old.Content))
			{
				changed = document.With(at, Decorations.WithConditionsOf(old.Content, old));
			}
			else
			{
				throw new InvalidOperationException(DesignerStrings.EditConditionsInTheWay);
			}
		}
		else if (change(null) is DecorationElement made)
		{
			ElementPath around = Decorations.WhereNew(run, slot);
			DocumentElement inside = document.Get(around);

			// Around the whole run, it's the outermost now, so the conditions move out to it
			changed = around.Equals(run.Outermost) && Decorations.HasConditions(inside)
				? document.With(around, Decorations.WithConditionsOf(made with { Content = Decorations.WithConditionsOf(inside, null) }, inside))
				: document.With(around, made with { Content = inside });
		}
		else
		{
			changed = document;
		}

		return new EditResult(changed, OutlineTarget.Element(changed.Find(element) ?? run.Element));
	}

	/// <summary>
	/// Gets the slots a decoration can go in, in order.
	/// </summary>
	/// <param name="decoration">The decoration.</param>
	/// <param name="framed">Whether a border or a background is inside it, which makes padding a margin.</param>
	/// <returns>The slots.</returns>
	private static DecorationSlot[] SlotsFor(DecorationElement decoration, bool framed)
	{
		return decoration switch
		{
			ShowOnceElement         => [DecorationSlot.ShowOnce],
			KeepTogetherElement     => [DecorationSlot.KeepTogether],
			AlignElement            => [DecorationSlot.Align],
			SizeElement             => [DecorationSlot.Size],
			PaddingElement          => framed ? [DecorationSlot.Margin, DecorationSlot.Padding] : [DecorationSlot.Padding, DecorationSlot.Margin],
			BorderElement           => [DecorationSlot.Border],
			BackgroundElement       => [DecorationSlot.Background],
			DefaultTextStyleElement => [DecorationSlot.TextStyle],
			_                       => [],
		};
	}

	/// <summary>
	/// Gets what a new decoration in a slot would go around, in a run read already.
	/// </summary>
	/// <param name="run">The run.</param>
	/// <param name="slot">The slot.</param>
	/// <returns>The path of what it would go around.</returns>
	private static ElementPath WhereNew(DecorationRun run, DecorationSlot slot)
	{
		if (!run.InOrder)
		{
			return slot <= DecorationSlot.Size ? run.Outermost : run.Element;
		}

		ElementPath? before = run.Slots.Where(pair => pair.Key < slot).OrderBy(pair => pair.Key).Select(pair => pair.Value).LastOrDefault();

		return before?.Child(0) ?? run.Outermost;
	}

	/// <summary>
	/// Gets whether an element has Repeat, When or Unless.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it has.</returns>
	private static bool HasConditions(DocumentElement element)
	{
		return element.Repeat is not null || element.When is not null || element.Unless is not null;
	}

	/// <summary>
	/// Gives an element another's Repeat, When and Unless, or takes its own away.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="from">Whose to give it, or <see langword="null"/> for none.</param>
	/// <returns>The element.</returns>
	private static T WithConditionsOf<T>(T element, DocumentElement? from)
		where T : DocumentElement
	{
		return element with { Repeat = from?.Repeat, When = from?.When, Unless = from?.Unless };
	}
}
