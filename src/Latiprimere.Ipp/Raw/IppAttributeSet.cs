using SharpIpp.Protocol.Models;
using Range = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.Ipp.Raw;

/// <summary>
/// A group of IPP attributes, each with its values: a plain value is one item, and a collection is its start, its members
/// and its end.
/// </summary>
/// <remarks>
/// SharpIppNext reads a group as one flat list, and fills in names that the wire leaves empty: those inside a collection
/// and those of an attribute's second and later values. It writes names as they are, so what is read here has them emptied
/// again; otherwise a printer's paper sizes couldn't be read by anyone they are passed on to (ADR 0094, CP-2).
/// </remarks>
internal sealed class IppAttributeSet
{
	private static readonly Tag DeleteAttribute = (Tag)0x16;   // IPP's out-of-band value that removes an attribute

	private readonly List<string> names;                       // The attributes' names, in the order they came
	private readonly Dictionary<string, List<IppAttribute[]>> values; // Their values

	/// <summary>
	/// Initialises a new instance of the <see cref="IppAttributeSet"/> class, empty.
	/// </summary>
	internal IppAttributeSet()
	{
		this.names = [];
		this.values = new Dictionary<string, List<IppAttribute[]>>(StringComparer.Ordinal);
	}

	/// <summary>
	/// Gets how many values there are, each part of a collection counted as one.
	/// </summary>
	internal int Count
	{
		get
		{
			return this.values.Values.Sum(list => list.Sum(value => value.Length));
		}
	}

	/// <summary>
	/// Gets the attributes' names, in the order they came.
	/// </summary>
	internal IReadOnlyList<string> Names
	{
		get
		{
			return this.names;
		}
	}

	/// <summary>
	/// Reads a group.
	/// </summary>
	/// <param name="attributes">The group, as SharpIppNext read it.</param>
	/// <returns>The attributes. Where one is given twice, the first counts.</returns>
	/// <exception cref="FormatException">A collection begins and doesn't end, or ends and didn't begin.</exception>
	internal static IppAttributeSet Read(IReadOnlyList<IppAttribute> attributes)
	{
		IppAttributeSet set = new IppAttributeSet();
		string current = string.Empty;    // The attribute being read
		bool isSkipped = false;           // Whether it was given before
		int index = 0;

		while (index < attributes.Count)
		{
			IppAttribute first = attributes[index];

			if (first.Tag == Tag.EndCollection || (string.IsNullOrEmpty(first.Name) && current.Length == 0))
			{
				throw new FormatException("An attribute has no name.");
			}

			if (!string.IsNullOrEmpty(first.Name) && first.Name != current)
			{
				current = first.Name;
				isSkipped = set.values.ContainsKey(current);
			}

			int end = IppAttributeSet.FindEnd(attributes, index);

			if (!isSkipped)
			{
				set.Add(current, IppAttributeSet.WithoutInnerNames(attributes, index, end));
			}

			index = end;
		}

		return set;
	}

	/// <summary>
	/// Adds a value to an attribute, or the attribute if it isn't there.
	/// </summary>
	/// <param name="tag">The value's type.</param>
	/// <param name="name">The attribute.</param>
	/// <param name="value">The value.</param>
	/// <returns>This set.</returns>
	internal IppAttributeSet Add(Tag tag, string name, string value)
	{
		return this.Add(name, [new IppAttribute(tag, name, value)]);
	}

	/// <summary>
	/// Adds a value to an attribute, or the attribute if it isn't there.
	/// </summary>
	/// <param name="tag">The value's type.</param>
	/// <param name="name">The attribute.</param>
	/// <param name="value">The value.</param>
	/// <returns>This set.</returns>
	internal IppAttributeSet Add(Tag tag, string name, int value)
	{
		return this.Add(name, [new IppAttribute(tag, name, value)]);
	}

	/// <summary>
	/// Adds a value to an attribute, or the attribute if it isn't there.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <param name="value">The value.</param>
	/// <returns>This set.</returns>
	internal IppAttributeSet Add(string name, bool value)
	{
		return this.Add(name, [new IppAttribute(Tag.Boolean, name, value)]);
	}

	/// <summary>
	/// Adds a time.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <param name="value">The time, or <see langword="null"/> for IPP's <c>no-value</c>.</param>
	/// <returns>This set.</returns>
	internal IppAttributeSet Add(string name, DateTimeOffset? value)
	{
		return this.Add(name, [value is { } time ? new IppAttribute(Tag.DateTime, name, time) : new IppAttribute(Tag.NoValue, name, NoValue.Instance)]);
	}

	/// <summary>
	/// Adds a value.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <param name="value">The value.</param>
	/// <returns>These attributes.</returns>
	internal IppAttributeSet Add(string name, Range value)
	{
		return this.Add(name, [new IppAttribute(Tag.RangeOfInteger, name, value)]);
	}

	/// <summary>
	/// Adds a value.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <param name="value">The value.</param>
	/// <returns>These attributes.</returns>
	internal IppAttributeSet Add(string name, Resolution value)
	{
		return this.Add(name, [new IppAttribute(Tag.Resolution, name, value)]);
	}

	/// <summary>
	/// Adds a value that is a collection.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <param name="members">The collection's members.</param>
	/// <returns>These attributes.</returns>
	internal IppAttributeSet Add(string name, IppAttributeSet members)
	{
		return this.Add(name, IppAttributeSet.ToCollection(name, members));
	}

	/// <summary>
	/// Adds a value of another attribute, which isn't a collection.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <param name="value">The value, under whatever name.</param>
	/// <returns>These attributes.</returns>
	internal IppAttributeSet Add(string name, IppAttribute value)
	{
		return this.Add(name, [IppAttributeSet.WithName(value, name)]);
	}

	/// <summary>
	/// Adds an attribute without a value.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <returns>These attributes.</returns>
	internal IppAttributeSet AddNoValue(string name)
	{
		return this.Add(name, [new IppAttribute(Tag.NoValue, name, NoValue.Instance)]);
	}

	/// <summary>
	/// Adds an attribute whose value IPP calls <c>unknown</c>.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>This set.</returns>
	internal IppAttributeSet AddUnknown(string name)
	{
		return this.Add(name, [new IppAttribute(Tag.Unknown, name, NoValue.Instance)]);
	}

	/// <summary>
	/// Adds an attribute that isn't taken, whatever its value, as an answer names it (RFC 8011, 4.1.7).
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>This set.</returns>
	internal IppAttributeSet AddUnsupported(string name)
	{
		return this.Add(name, [new IppAttribute(Tag.Unsupported, name, NoValue.Instance)]);
	}

	/// <summary>
	/// Copies an attribute from another set, in place of this one's.
	/// </summary>
	/// <param name="other">The other set.</param>
	/// <param name="name">The attribute. Nothing changes if the other set doesn't have it.</param>
	/// <returns>This set.</returns>
	internal IppAttributeSet Copy(IppAttributeSet other, string name)
	{
		if (other.values.TryGetValue(name, out List<IppAttribute[]>? copied))
		{
			this.Replace(name, [.. copied]);
		}

		return this;
	}

	/// <summary>
	/// Checks whether an attribute is there.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>Whether it is.</returns>
	internal bool Has(string name)
	{
		return this.values.ContainsKey(name);
	}

	/// <summary>
	/// Reads an attribute's text values.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>The values that are text, without their languages.</returns>
	internal IReadOnlyList<string> GetTexts(string name)
	{
		return this.GetPlainValues(name)
			.Select(value => value switch
			{
				string text             => text,
				StringWithLanguage text => text.Value,
				_                       => null
			})
			.OfType<string>()
			.ToList();
	}

	/// <summary>
	/// Reads an attribute's first text value.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>The value, or <see langword="null"/>.</returns>
	internal string? GetText(string name)
	{
		return this.GetTexts(name) is [string first, ..] ? first : null;
	}

	/// <summary>
	/// Reads an attribute's integer and enum values.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>The values that are numbers.</returns>
	internal IReadOnlyList<int> GetIntegers(string name)
	{
		return this.GetPlainValues(name).OfType<int>().ToList();
	}

	/// <summary>
	/// Reads an attribute's first integer or enum value.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>The value, or <see langword="null"/>.</returns>
	internal int? GetInteger(string name)
	{
		return this.GetPlainValues(name).OfType<int>().Select(value => (int?)value).FirstOrDefault();
	}

	/// <summary>
	/// Gets an attribute's values that are ranges, or whole numbers, each as a range of one.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The values.</returns>
	internal IReadOnlyList<Range> GetRanges(string name)
	{
		return this.GetPlainValues(name)
			.Select(value => value switch
			{
				Range range => (Range?)range,
				int number  => new Range(number, number),
				_           => null
			})
			.OfType<Range>()
			.ToList();
	}

	/// <summary>
	/// Gets an attribute's first value, if it is a resolution.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The value, or <see langword="null"/>.</returns>
	internal Resolution? GetResolution(string name)
	{
		return this.GetPlainValues(name).FirstOrDefault() is Resolution resolution ? resolution : null;
	}

	/// <summary>
	/// Gets an attribute's first value, if it is a time.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The value, or <see langword="null"/>.</returns>
	internal DateTimeOffset? GetTime(string name)
	{
		return this.GetPlainValues(name).FirstOrDefault() is DateTimeOffset time ? time : null;
	}

	/// <summary>
	/// Gets an attribute's values that are collections.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <returns>Each collection's members.</returns>
	/// <exception cref="FormatException">A collection has a value before the name of its member.</exception>
	internal IReadOnlyList<IppAttributeSet> GetCollections(string name)
	{
		return this.values.TryGetValue(name, out List<IppAttribute[]>? found)
			? found.Where(value => value[0].Tag == Tag.BegCollection).Select(IppAttributeSet.FromCollection).ToList()
			: [];
	}

	/// <summary>
	/// Gets an attribute's values that aren't collections, as they are.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The values.</returns>
	internal IReadOnlyList<IppAttribute> GetPlainAttributes(string name)
	{
		return this.values.TryGetValue(name, out List<IppAttribute[]>? found)
			? found.Where(value => value.Length == 1).Select(value => value[0]).ToList()
			: [];
	}

	/// <summary>
	/// Reads an attribute's boolean value.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>Whether it is true.</returns>
	internal bool IsTrue(string name)
	{
		return this.GetPlainValues(name).FirstOrDefault() is true;
	}

	/// <summary>
	/// Checks whether an attribute's first value has a type.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <param name="tag">The type.</param>
	/// <returns>Whether it has.</returns>
	internal bool HasTag(string name, Tag tag)
	{
		return this.values.TryGetValue(name, out List<IppAttribute[]>? found) && found[0][0].Tag == tag;
	}

	/// <summary>
	/// Copies the attributes whose name passes a check.
	/// </summary>
	/// <param name="isKept">The check.</param>
	/// <returns>The copy.</returns>
	internal IppAttributeSet Where(Func<string, bool> isKept)
	{
		IppAttributeSet set = new IppAttributeSet();

		foreach (string name in this.names.Where(isKept))
		{
			set.Copy(this, name);
		}

		return set;
	}

	/// <summary>
	/// Makes a copy with an attribute's text values that pass a check, and without the attribute if none does.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <param name="isKept">The check.</param>
	/// <returns>The copy.</returns>
	internal IppAttributeSet WhereText(string name, Func<string, bool> isKept)
	{
		IppAttributeSet set = this.Where(_ => true);

		if (this.values.TryGetValue(name, out List<IppAttribute[]>? found))
		{
			set.Replace(name, found.Where(value => value[0].Value is not string text || isKept(text)).ToList());
		}

		return set;
	}

	/// <summary>
	/// Applies an office's update: each attribute replaces the one there. A name with a place, such as
	/// <c>media-col-database.3</c> or <c>media-col-database.12-30</c>, replaces only those of the attribute's values,
	/// counted from 1, and IPP's <c>delete-attribute</c> removes them (PWG 5100.18, 5.10).
	/// </summary>
	/// <param name="update">The update.</param>
	/// <returns>The attributes, updated.</returns>
	/// <exception cref="FormatException">A place isn't one the attribute has.</exception>
	internal IppAttributeSet Apply(IppAttributeSet update)
	{
		List<(string Name, int First, int Last, List<IppAttribute[]> Values)> sparse = [];
		Dictionary<string, List<IppAttribute[]>> whole = new Dictionary<string, List<IppAttribute[]>>(StringComparer.Ordinal);

		foreach (string name in update.names)
		{
			List<IppAttribute[]> replacement = update.values[name][0][0].Tag == IppAttributeSet.DeleteAttribute ? [] : update.values[name];
			int dot = name.LastIndexOf('.');

			if (dot < 0)
			{
				whole.Add(name, replacement);

				continue;
			}

			string[] places = name[(dot + 1)..].Split('-');

			if (places.Length > 2
				|| !int.TryParse(places[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int first)
				|| !int.TryParse(places[^1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int last)
				|| first < 1
				|| last < first)
			{
				throw new FormatException("An attribute's place can't be read.");
			}

			sparse.Add((name[..dot], first, last, replacement));
		}

		// Made anew instead of changed, as removing thousands of names one by one takes seconds
		IppAttributeSet result = this.Where(name => !whole.TryGetValue(name, out List<IppAttribute[]>? replacement) || replacement.Count > 0);

		foreach ((string name, List<IppAttribute[]> replacement) in whole.Where(change => change.Value.Count > 0))
		{
			result.Replace(name, replacement);
		}

		Dictionary<string, List<IppAttribute[]>> edited = new Dictionary<string, List<IppAttribute[]>>(StringComparer.Ordinal);

		// From the last place to the first, so a change that adds or removes values doesn't move the others' places
		foreach ((string name, int first, int last, List<IppAttribute[]> replacement) in sparse.OrderByDescending(change => change.First))
		{
			// The result's own list, copied from this set's or from the update's only the first time
			if (!edited.TryGetValue(name, out List<IppAttribute[]>? changed))
			{
				changed = [.. result.values.GetValueOrDefault(name) ?? []];
				edited.Add(name, changed);
			}

			// One past the end adds to it
			if (first > changed.Count + 1)
			{
				throw new FormatException("An attribute's place is past its end.");
			}

			changed.RemoveRange(first - 1, Math.Min(last, changed.Count) - first + 1);
			changed.InsertRange(first - 1, replacement);
		}

		foreach ((string name, List<IppAttribute[]> changed) in edited)
		{
			result.Replace(name, changed);
		}

		return result;
	}

	/// <summary>
	/// Gets the attributes as SharpIppNext writes them.
	/// </summary>
	/// <returns>One flat list.</returns>
	internal List<IppAttribute> ToList()
	{
		List<IppAttribute> list = [];

		foreach (string name in this.names)
		{
			foreach ((int index, IppAttribute[] value) in this.values[name].Index())
			{
				// SharpIppNext empties the name of a plain value that repeats the one before, but not of a collection
				bool isNamed = index == 0 || value.Length == 1;
				list.Add(IppAttributeSet.WithName(value[0], isNamed ? name : string.Empty));
				list.AddRange(value.AsSpan(1));
			}
		}

		return list;
	}

	/// <summary>
	/// Makes a collection's value of its members.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <param name="members">The members.</param>
	/// <returns>The value.</returns>
	private static IppAttribute[] ToCollection(string name, IppAttributeSet members)
	{
		List<IppAttribute> value = [new IppAttribute(Tag.BegCollection, name, NoValue.Instance)];

		foreach (string member in members.names)
		{
			value.Add(new IppAttribute(Tag.MemberAttrName, string.Empty, member));

			foreach (IppAttribute[] given in members.values[member])
			{
				value.AddRange(given.Select(attribute => IppAttributeSet.WithName(attribute, string.Empty)));
			}
		}

		value.Add(new IppAttribute(Tag.EndCollection, string.Empty, NoValue.Instance));

		return [.. value];
	}

	/// <summary>
	/// Reads a collection's members.
	/// </summary>
	/// <param name="value">The collection's value.</param>
	/// <returns>The members.</returns>
	private static IppAttributeSet FromCollection(IppAttribute[] value)
	{
		IppAttributeSet members = new IppAttributeSet();
		string? current = null;  // The member being read
		int index = 1;

		while (index < value.Length - 1)
		{
			if (value[index].Tag == Tag.MemberAttrName)
			{
				current = value[index].Value as string;
				index++;

				continue;
			}

			if (string.IsNullOrEmpty(current))
			{
				throw new FormatException("A collection has a value without a name.");
			}

			int end = IppAttributeSet.FindEnd(value, index);
			members.Add(current, value[index..end]);
			index = end;
		}

		return members;
	}

	/// <summary>
	/// Finds where a value ends.
	/// </summary>
	/// <param name="attributes">The group.</param>
	/// <param name="start">Where the value starts.</param>
	/// <returns>The place after it.</returns>
	/// <exception cref="FormatException">A collection doesn't end.</exception>
	private static int FindEnd(IReadOnlyList<IppAttribute> attributes, int start)
	{
		int depth = 0;

		for (int index = start; index < attributes.Count; index++)
		{
			if (attributes[index].Tag == Tag.BegCollection)
			{
				depth++;
			}
			else if (attributes[index].Tag == Tag.EndCollection)
			{
				depth--;
			}

			if (depth == 0)
			{
				return index + 1;
			}
		}

		throw new FormatException("A collection doesn't end.");
	}

	/// <summary>
	/// Copies a value, emptying the names of all but its first item.
	/// </summary>
	/// <param name="attributes">The group.</param>
	/// <param name="start">Where the value starts.</param>
	/// <param name="end">The place after it.</param>
	/// <returns>The value.</returns>
	private static IppAttribute[] WithoutInnerNames(IReadOnlyList<IppAttribute> attributes, int start, int end)
	{
		IppAttribute[] value = new IppAttribute[end - start];
		value[0] = attributes[start];

		for (int index = start + 1; index < end; index++)
		{
			value[index - start] = IppAttributeSet.WithName(attributes[index], string.Empty);
		}

		return value;
	}

	/// <summary>
	/// Copies an item under another name.
	/// </summary>
	/// <param name="attribute">The item.</param>
	/// <param name="name">The name.</param>
	/// <returns>The copy.</returns>
	/// <exception cref="FormatException">Its value is of a type that can't be passed on.</exception>
	private static IppAttribute WithName(IppAttribute attribute, string name)
	{
		return attribute.Value switch
		{
			int value                => new IppAttribute(attribute.Tag, name, value),
			bool value               => new IppAttribute(attribute.Tag, name, value),
			string value             => new IppAttribute(attribute.Tag, name, value),
			DateTimeOffset value     => new IppAttribute(attribute.Tag, name, value),
			NoValue value            => new IppAttribute(attribute.Tag, name, value),
			Range value              => new IppAttribute(attribute.Tag, name, value),
			Resolution value         => new IppAttribute(attribute.Tag, name, value),
			StringWithLanguage value => new IppAttribute(attribute.Tag, name, value),
			OctetString value        => new IppAttribute(attribute.Tag, name, value),
			byte[] value             => new IppAttribute(attribute.Tag, name, value),
			_                        => throw new FormatException("An attribute's type isn't known.")
		};
	}

	/// <summary>
	/// Reads an attribute's plain values.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>The values that aren't collections; none if it isn't there.</returns>
	private IEnumerable<object> GetPlainValues(string name)
	{
		return this.values.TryGetValue(name, out List<IppAttribute[]>? found)
			? found.Where(value => value.Length == 1).Select(value => value[0].Value)
			: [];
	}

	/// <summary>
	/// Adds a value to an attribute, or the attribute if it isn't there.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <param name="value">The value's items.</param>
	/// <returns>This set.</returns>
	private IppAttributeSet Add(string name, IppAttribute[] value)
	{
		if (!this.values.TryGetValue(name, out List<IppAttribute[]>? list))
		{
			list = [];
			this.values.Add(name, list);
			this.names.Add(name);
		}

		list.Add(value);

		return this;
	}

	/// <summary>
	/// Replaces an attribute's values, or removes it if there are none.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <param name="replacement">Its values.</param>
	private void Replace(string name, List<IppAttribute[]> replacement)
	{
		if (replacement.Count == 0)
		{
			this.values.Remove(name);
			this.names.Remove(name);

			return;
		}

		if (!this.values.ContainsKey(name))
		{
			this.names.Add(name);
		}

		this.values[name] = replacement;
	}
}
