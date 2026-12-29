using System.Globalization;
using System.Numerics;

namespace Latiprimere;

/// <summary>
/// Whole numbers as printers and protocols write them, the same in every culture, and their limits.
/// </summary>
internal static class WholeNumbers
{
	/// <summary>
	/// Reads a whole number, which may have a sign.
	/// </summary>
	/// <typeparam name="T">The kind of number.</typeparam>
	/// <param name="text">The text, or <see langword="null"/>.</param>
	/// <returns>The number, or <see langword="null"/> if it isn't one, or is too large for its kind.</returns>
	internal static T? Read<T>(string? text)
		where T : struct, IBinaryInteger<T>
	{
		return T.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out T number) ? number : null;
	}

	/// <summary>
	/// Reads a whole number written in digits only, so never a negative one.
	/// </summary>
	/// <typeparam name="T">The kind of number.</typeparam>
	/// <param name="text">The text, or <see langword="null"/>.</param>
	/// <returns>The number, or <see langword="null"/> if it isn't one, or is too large for its kind.</returns>
	internal static T? ReadDigits<T>(string? text)
		where T : struct, IBinaryInteger<T>
	{
		return T.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out T number) ? number : null;
	}

	/// <summary>
	/// Says whether a number is whole, and inside its limits.
	/// </summary>
	/// <param name="number">The number.</param>
	/// <param name="min">The smallest, or <see langword="null"/> for the smallest a <see cref="long"/> holds.</param>
	/// <param name="max">The largest, or <see langword="null"/> for the largest a <see cref="long"/> holds.</param>
	/// <returns>Whether it is.</returns>
	internal static bool IsWithin(decimal number, long? min, long? max)
	{
		return decimal.IsInteger(number) && number >= (min ?? long.MinValue) && number <= (max ?? long.MaxValue);
	}
}
