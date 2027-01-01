namespace Latiprimere;

/// <summary>
/// Between a setting's value and none: an enum's or number's default stands for "not set" in
/// <see cref="PrintOptions"/>, where a list of choices has <see langword="null"/>.
/// </summary>
/// <remarks>A class rather than extensions, which would show up on every value in each library (ADR 0085, D6).</remarks>
internal static class ValueDefaults
{
	/// <summary>
	/// Gives a value, or <see langword="null"/> when it is its type's default, such as an enum's 0.
	/// </summary>
	/// <typeparam name="T">The kind of value.</typeparam>
	/// <param name="value">The value.</param>
	/// <returns>The value, or <see langword="null"/>.</returns>
	internal static T? NullIfDefault<T>(T value)
		where T : struct
	{
		return EqualityComparer<T>.Default.Equals(value, default) ? null : value;
	}

	/// <summary>
	/// Gives a value whose kind isn't known until it is read, or another when it is <see langword="null"/> or of another
	/// kind.
	/// </summary>
	/// <typeparam name="T">The kind of value.</typeparam>
	/// <param name="value">The value, or <see langword="null"/>.</param>
	/// <param name="fallback">What to give instead.</param>
	/// <returns>The value, or <paramref name="fallback"/>.</returns>
	internal static T GetValueOr<T>(object? value, T fallback)
		where T : struct
	{
		return value is T given ? given : fallback;
	}
}
