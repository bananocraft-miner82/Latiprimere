namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The properties several elements share, for the panel to show and change together (ADR 0081 as amended on
/// 2026-12-26, step 2). Each reads and writes every element's own property, in order, so what one can't take is
/// refused for them all. None of the elements is inside another, so changing what's around one moves none of the rest.
/// </summary>
internal static class SharedProperties
{
	/// <summary>
	/// Gets the properties elements share: those all of them have, that can be changed, and that aren't what each says.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, two or more, none inside another. The properties are in the first's order.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/> where there are none.</param>
	/// <returns>The properties.</returns>
	public static IReadOnlyList<DesignProperty> For(DesignDocument document, IReadOnlyList<ElementPath> paths, PageMeasures? page = null)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);

		return SharedProperties.Together(document, paths.Select(path => ElementProperties.For(document, path, page)));
	}

	/// <summary>
	/// Makes one list of properties of several: those in all of them, each reading and writing every one's own. A text
	/// whose parts have styles of their own shares its style's properties between them this way too.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="lists">The lists, one or more. The properties are in the first's order.</param>
	/// <returns>The properties.</returns>
	public static IReadOnlyList<DesignProperty> Together(DesignDocument document, IEnumerable<IReadOnlyList<DesignProperty>> lists)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(lists);

		List<List<DesignProperty>> each = lists.Select(list => list.Where(SharedProperties.CanBeShared).ToList()).ToList();
		List<DesignProperty> shared = new List<DesignProperty>();

		foreach (DesignProperty property in each[0])
		{
			List<DesignProperty> parts = [property];

			foreach (List<DesignProperty> others in each.Skip(1))
			{
				if (others.Find(other => SharedProperties.AreAlike(document, property, other)) is not DesignProperty found)
				{
					break;
				}

				// Taken once, so the format of a placeholder written twice goes with the other's second
				others.Remove(found);
				parts.Add(found);
			}

			if (parts.Count == each.Count)
			{
				shared.Add(SharedProperties.Combined(parts));
			}
		}

		return shared;
	}

	/// <summary>
	/// Gets whether a property can be shared: not a button, nor one that only tells something, nor what an element says.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <returns>Whether it can.</returns>
	private static bool CanBeShared(DesignProperty property)
	{
		return property is not ActionDesignProperty && !property.IsReadOnly && !property.IsContent;
	}

	/// <summary>
	/// Gets whether two elements' properties are the same one, taking the same values.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="first">One.</param>
	/// <param name="second">The other.</param>
	/// <returns>Whether they are.</returns>
	private static bool AreAlike(DesignDocument document, DesignProperty first, DesignProperty second)
	{
		return first.Group == second.Group && first.Name == second.Name && (first, second) switch
		{
			(BooleanDesignProperty, BooleanDesignProperty)       => true,
			(ChoiceDesignProperty one, ChoiceDesignProperty two) => one.Choices.SequenceEqual(two.Choices),
			(TextDesignProperty { Input: NumberInput one }, TextDesignProperty { Input: NumberInput two }) => one.Unit == two.Unit && one.IsWhole == two.IsWhole,
			(TextDesignProperty one, TextDesignProperty two)     => one.Input?.GetType() == two.Input?.GetType(),

			// What a family falls back to is the family's, wherever it's used
			(FontDesignProperty one, FontDesignProperty two)     => one.IsFallback == two.IsFallback && (!one.IsFallback || one.Family(document).Name == two.Family(document).Name),
			_                                                    => false
		};
	}

	/// <summary>
	/// Makes one property of several elements'.
	/// </summary>
	/// <param name="parts">Each element's.</param>
	/// <returns>The property, which reads the first's value.</returns>
	private static DesignProperty Combined(List<DesignProperty> parts)
	{
		// One that's already several's, as a text's with parts in different styles, is each of them
		parts = parts.SelectMany(part => part.Parts.Count > 0 ? part.Parts : [part]).ToList();
		bool restructures = parts.Exists(part => part.Restructures);
		bool needsRoom = parts.Exists(part => part.NeedsRoom);

		return parts[0] switch
		{
			BooleanDesignProperty first => new BooleanDesignProperty(
				first.Group,
				first.Name,
				first.Read,
				(document, value) => SharedProperties.WriteEach<BooleanDesignProperty>(parts, document, (changed, part) => part.Write(changed, value)))
			{
				Parts = parts, Restructures = restructures, NeedsRoom = needsRoom
			},
			ChoiceDesignProperty first => new ChoiceDesignProperty(
				first.Group,
				first.Name,
				first.Choices,
				first.Read,
				(document, index) => SharedProperties.WriteEach<ChoiceDesignProperty>(parts, document, (changed, part) => part.Write(changed, index)))
			{
				Parts = parts, Restructures = restructures, NeedsRoom = needsRoom
			},
			FontDesignProperty first => new FontDesignProperty(
				first.Group,
				first.Name,
				first.Family,
				(document, family) => SharedProperties.WriteEach<FontDesignProperty>(parts, document, (changed, part) => part.Write(changed, family)),
				first.IsFallback)
			{
				Parts = parts, Restructures = restructures, NeedsRoom = needsRoom
			},
			TextDesignProperty first => new TextDesignProperty(
				first.Group,
				first.Name,
				first.Hint,
				first.Read,
				(document, text) => SharedProperties.WriteEach<TextDesignProperty>(parts, document, (changed, part) => part.Write(changed, text)))
			{
				Parts = parts, Restructures = restructures, NeedsRoom = needsRoom, Input = first.Input, IsMultiline = first.IsMultiline
			},
			_ => throw new ArgumentException("A property that can't be shared: " + parts[0].Name, nameof(parts))
		};
	}

	/// <summary>
	/// Changes each element's property.
	/// </summary>
	/// <typeparam name="T">The properties' kind.</typeparam>
	/// <param name="parts">The properties.</param>
	/// <param name="document">The document.</param>
	/// <param name="write">Makes the document with one of them changed.</param>
	/// <returns>The document with all of them changed.</returns>
	private static DesignDocument WriteEach<T>(List<DesignProperty> parts, DesignDocument document, Func<DesignDocument, T, DesignDocument> write)
		where T : DesignProperty
	{
		return parts.Cast<T>().Aggregate(document, write);
	}
}
