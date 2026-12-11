using System;
using System.Collections;
using System.Collections.Generic;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// An array compared by its items, so the generator's models compare equal when nothing in them has changed and its
/// steps aren't run again.
/// </summary>
/// <typeparam name="T">The items' type.</typeparam>
internal readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IEnumerable<T>
	where T : IEquatable<T>
{
	/// <summary>The items, or <see langword="null"/> for none.</summary>
	private readonly T[]? items;

	/// <summary>
	/// Initialises a new instance of the <see cref="EquatableArray{T}"/> struct.
	/// </summary>
	/// <param name="items">The items.</param>
	public EquatableArray(T[] items)
	{
		this.items = items;
	}

	/// <summary>
	/// Gets how many items there are.
	/// </summary>
	public int Count
	{
		get
		{
			return this.items?.Length ?? 0;
		}
	}

	/// <summary>
	/// Gets an item.
	/// </summary>
	/// <param name="index">Its index.</param>
	/// <returns>The item.</returns>
	public T this[int index]
	{
		get
		{
			return this.items![index];
		}
	}

	/// <inheritdoc/>
	public bool Equals(EquatableArray<T> other)
	{
		if (this.Count != other.Count)
		{
			return false;
		}

		for (int index = 0; index < this.Count; index++)
		{
			if (!this.items![index].Equals(other.items![index]))
			{
				return false;
			}
		}

		return true;
	}

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return obj is EquatableArray<T> other && this.Equals(other);
	}

	/// <inheritdoc/>
	public override int GetHashCode()
	{
		int hash = 17;

		for (int index = 0; index < this.Count; index++)
		{
			hash = unchecked((hash * 31) + this.items![index].GetHashCode());
		}

		return hash;
	}

	/// <inheritdoc/>
	public IEnumerator<T> GetEnumerator()
	{
		return ((IEnumerable<T>)(this.items ?? Array.Empty<T>())).GetEnumerator();
	}

	/// <inheritdoc/>
	IEnumerator IEnumerable.GetEnumerator()
	{
		return this.GetEnumerator();
	}
}
