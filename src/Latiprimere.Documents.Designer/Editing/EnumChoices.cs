using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The values of an enum as choices, named from the designer's strings as <c>Enum_TypeName_Value</c>, or by the value's
/// own name where there's no string for it.
/// </summary>
internal static class EnumChoices
{
	/// <summary>
	/// Gets an enum's values, in order.
	/// </summary>
	/// <typeparam name="T">The enum.</typeparam>
	/// <returns>Its values.</returns>
	public static T[] Values<T>()
		where T : struct, Enum
	{
		return Enum.GetValues<T>();
	}

	/// <summary>
	/// Gets the names of an enum's values, in order, as shown.
	/// </summary>
	/// <typeparam name="T">The enum.</typeparam>
	/// <returns>Their names.</returns>
	public static string[] Names<T>()
		where T : struct, Enum
	{
		return Enum.GetValues<T>().Select(EnumChoices.Name).ToArray();
	}

	/// <summary>
	/// Gets the name of an enum's value, as shown.
	/// </summary>
	/// <typeparam name="T">The enum.</typeparam>
	/// <param name="value">The value.</param>
	/// <returns>Its name.</returns>
	public static string Name<T>(T value)
		where T : struct, Enum
	{
		string name = value.ToString();

		return DesignerStrings.ResourceManager.GetString("Enum_" + typeof(T).Name + "_" + name, DesignerStrings.Culture) ?? name;
	}

	/// <summary>
	/// Gets the index of an enum's value among its values.
	/// </summary>
	/// <typeparam name="T">The enum.</typeparam>
	/// <param name="value">The value.</param>
	/// <returns>Its index, or -1 if it isn't one of them.</returns>
	public static int IndexOf<T>(T value)
		where T : struct, Enum
	{
		return Array.IndexOf(Enum.GetValues<T>(), value);
	}
}
