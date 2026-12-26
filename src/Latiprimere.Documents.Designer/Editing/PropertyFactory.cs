using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Makes properties that read and change one element, at a path, from functions on that element's own type, so each
/// element's list of properties is a list of one-liners.
/// </summary>
internal static class PropertyFactory
{
	/// <summary>
	/// Makes a property edited as text.
	/// </summary>
	/// <typeparam name="T">The element's type.</typeparam>
	/// <param name="path">Where the element is.</param>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="hint">How to give its value, or <see langword="null"/>.</param>
	/// <param name="read">Reads the value as text.</param>
	/// <param name="write">Makes the element with the value changed, or <see langword="null"/> if it can't be
	/// changed here.</param>
	/// <param name="input">What sort of value it takes, or <see langword="null"/> for any text.</param>
	/// <param name="isContent">Whether it's what the element says, which isn't offered for several at once.</param>
	/// <returns>The property.</returns>
	public static TextDesignProperty Text<T>(ElementPath path, string group, string name, string? hint, Func<T, string> read, Func<T, string, T>? write, PropertyInput? input = null, bool isContent = false)
		where T : DocumentElement
	{
		return new TextDesignProperty(
			group,
			name,
			hint,
			document => read((T)document.Get(path)),
			write is null ? null : (document, text) => document.With(path, write((T)document.Get(path), text))) { Input = input, IsContent = isContent };
	}

	/// <summary>
	/// Makes a property that is on or off.
	/// </summary>
	/// <typeparam name="T">The element's type.</typeparam>
	/// <param name="path">Where the element is.</param>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="read">Reads the value.</param>
	/// <param name="write">Makes the element with the value changed.</param>
	/// <returns>The property.</returns>
	public static BooleanDesignProperty Boolean<T>(ElementPath path, string group, string name, Func<T, bool> read, Func<T, bool, T> write)
		where T : DocumentElement
	{
		return new BooleanDesignProperty(
			group,
			name,
			document => read((T)document.Get(path)),
			(document, value) => document.With(path, write((T)document.Get(path), value)));
	}

	/// <summary>
	/// Makes a property with one of an enum's values.
	/// </summary>
	/// <typeparam name="T">The element's type.</typeparam>
	/// <typeparam name="TEnum">The enum.</typeparam>
	/// <param name="path">Where the element is.</param>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="read">Reads the value.</param>
	/// <param name="write">Makes the element with the value changed.</param>
	/// <returns>The property.</returns>
	public static ChoiceDesignProperty Choice<T, TEnum>(ElementPath path, string group, string name, Func<T, TEnum> read, Func<T, TEnum, T> write)
		where T : DocumentElement
		where TEnum : struct, Enum
	{
		return new ChoiceDesignProperty(
			group,
			name,
			EnumChoices.Names<TEnum>(),
			document => EnumChoices.IndexOf(read((T)document.Get(path))),
			(document, index) => document.With(path, write((T)document.Get(path), EnumChoices.Values<TEnum>()[index])));
	}

	/// <summary>
	/// Makes a property with one of an enum's values, or none, which comes first among the choices.
	/// </summary>
	/// <typeparam name="T">The element's type.</typeparam>
	/// <typeparam name="TEnum">The enum.</typeparam>
	/// <param name="path">Where the element is.</param>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="read">Reads the value.</param>
	/// <param name="write">Makes the element with the value changed.</param>
	/// <returns>The property.</returns>
	public static ChoiceDesignProperty OptionalChoice<T, TEnum>(ElementPath path, string group, string name, Func<T, TEnum?> read, Func<T, TEnum?, T> write)
		where T : DocumentElement
		where TEnum : struct, Enum
	{
		return new ChoiceDesignProperty(
			group,
			name,
			[DesignerStrings.NotSet, .. EnumChoices.Names<TEnum>()],
			document => read((T)document.Get(path)) is TEnum value ? EnumChoices.IndexOf(value) + 1 : 0,
			(document, index) => document.With(path, write((T)document.Get(path), index == 0 ? null : EnumChoices.Values<TEnum>()[index - 1])));
	}

	/// <summary>
	/// Makes a property edited as text that belongs to an element's place in its parent, such as a row item's width,
	/// read and changed on the parent.
	/// </summary>
	/// <typeparam name="TParent">The parent's type.</typeparam>
	/// <param name="path">Where the element is.</param>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="hint">How to give its value, or <see langword="null"/>.</param>
	/// <param name="read">Reads the value as text, from the parent and the element's index in it.</param>
	/// <param name="write">Makes the parent with the value changed.</param>
	/// <param name="input">What sort of value it takes, or <see langword="null"/> for any text.</param>
	/// <returns>The property.</returns>
	public static TextDesignProperty Placement<TParent>(ElementPath path, string group, string name, string? hint, Func<TParent, int, string> read, Func<TParent, int, string, TParent> write, PropertyInput? input = null)
		where TParent : DocumentElement
	{
		ElementPath parent = path.Parent();
		int index = path.Indexes[^1];

		return new TextDesignProperty(
			group,
			name,
			hint,
			document => read((TParent)document.Get(parent), index),
			(document, text) => document.With(parent, write((TParent)document.Get(parent), index, text))) { Input = input };
	}
}
