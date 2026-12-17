using System.Collections.Immutable;
using System.Globalization;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Where an element is in a document: its part, then the index of each child from that part's root down to it, as
/// <see cref="ElementTree.Children"/> numbers them (ADR 0081, D5). A path stays the same while the tree changes around
/// it, so the selection can be found again after an edit.
/// </summary>
internal sealed class ElementPath : IEquatable<ElementPath>
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ElementPath"/> class.
	/// </summary>
	/// <param name="part">The part the element is in.</param>
	/// <param name="indexes">The child indexes from the part's root, empty for the root itself.</param>
	public ElementPath(DesignPart part, ImmutableArray<int> indexes)
	{
		this.Part = part;
		this.Indexes = indexes.IsDefault ? ImmutableArray<int>.Empty : indexes;
	}

	/// <summary>Gets the part the element is in.</summary>
	public DesignPart Part { get; }

	/// <summary>Gets the child indexes from the part's root, empty for the root itself.</summary>
	public ImmutableArray<int> Indexes { get; }

	/// <summary>Gets a value indicating whether this is the root of its part.</summary>
	public bool IsRoot
	{
		get
		{
			return this.Indexes.IsEmpty;
		}
	}

	/// <summary>
	/// Gets the root of a part.
	/// </summary>
	/// <param name="part">The part.</param>
	/// <returns>Its root's path.</returns>
	public static ElementPath Root(DesignPart part)
	{
		return new ElementPath(part, ImmutableArray<int>.Empty);
	}

	/// <summary>
	/// Gets the path of one of this element's children.
	/// </summary>
	/// <param name="index">The child's index.</param>
	/// <returns>Its path.</returns>
	public ElementPath Child(int index)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(index);

		return new ElementPath(this.Part, this.Indexes.Add(index));
	}

	/// <summary>
	/// Gets the path of the element this one is a child of.
	/// </summary>
	/// <returns>Its parent's path.</returns>
	/// <exception cref="InvalidOperationException">This is the root of its part.</exception>
	public ElementPath Parent()
	{
		if (this.IsRoot)
		{
			throw new InvalidOperationException("The root of a part has no parent.");
		}

		return new ElementPath(this.Part, this.Indexes.RemoveAt(this.Indexes.Length - 1));
	}

	/// <inheritdoc/>
	public bool Equals(ElementPath? other)
	{
		return other is not null && other.Part == this.Part && other.Indexes.SequenceEqual(this.Indexes);
	}

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return this.Equals(obj as ElementPath);
	}

	/// <inheritdoc/>
	public override int GetHashCode()
	{
		HashCode hash = default;
		hash.Add(this.Part);

		foreach (int index in this.Indexes)
		{
			hash.Add(index);
		}

		return hash.ToHashCode();
	}

	/// <inheritdoc/>
	public override string ToString()
	{
		return this.Part.ToString() + (this.IsRoot ? string.Empty : "/" + string.Join("/", this.Indexes.Select(index => index.ToString(CultureInfo.InvariantCulture))));
	}
}
