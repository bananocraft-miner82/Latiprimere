using System.Globalization;
using Avalonia.Data.Converters;

namespace Latiprimere.Dialogs.Avalonia.Views;

/// <summary>
/// Reads and writes the number in a field, with up to two decimals. A decimal point and a comma are both understood: a
/// field by itself reads "12.5" as 125 where the comma is the decimal separator.
/// </summary>
internal sealed class NumberConverter : IValueConverter
{
	/// <summary>Gets the converter.</summary>
	public static NumberConverter Instance { get; } = new NumberConverter();

	/// <summary>
	/// Reads what was typed.
	/// </summary>
	/// <param name="value">The text.</param>
	/// <param name="targetType">Not used.</param>
	/// <param name="parameter">Not used.</param>
	/// <param name="culture">The culture it was typed in.</param>
	/// <returns>The number, or <see langword="null"/> without a text.</returns>
	/// <exception cref="FormatException">It isn't a number. The field then goes back to the one it had.</exception>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		string? text = value as string;

		return string.IsNullOrWhiteSpace(text) ? null : TypedNumbers.Read(text, culture) ?? throw new FormatException();
	}

	/// <summary>
	/// Writes the number.
	/// </summary>
	/// <param name="value">The number, or <see langword="null"/>.</param>
	/// <param name="targetType">Not used.</param>
	/// <param name="parameter">Not used.</param>
	/// <param name="culture">The culture to write it for.</param>
	/// <returns>The text, empty without a number.</returns>
	public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		return value is decimal number ? number.ToString("0.##", culture) : string.Empty;
	}
}
