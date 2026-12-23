using Latiprimere.Documents.Resources;
using Latiprimere.Documents.Text;

namespace Latiprimere.Documents;

/// <summary>
/// A value a template fills from its model, by its path: <c>Customer.Name</c>, with an optional .NET format, such as
/// <c>d</c> for a short date or <c>C</c> for money, and a default for when the value is missing (ADR 0079, T3).
/// </summary>
/// <remarks>
/// <para>
/// A path is names separated by dots, each of letters, digits and underscores, read from the model, or from the item
/// inside a repeated element; <c>$root.</c> starts it from the model there too, and <c>$index</c> is the item's
/// number, from 1. Placeholders are explicit: text that happens to hold <c>{{</c> is printed as it is.
/// </para>
/// <para>
/// A value is formatted in the template's culture. Null anywhere along the path is a missing value: it prints the
/// default, or nothing.
/// </para>
/// </remarks>
public sealed record Placeholder
{
	/// <summary>
	/// The most characters a format may have: 64.
	/// </summary>
	public const int MaxFormatLength = 64;

	/// <summary>
	/// Initialises a new instance of the <see cref="Placeholder"/> class.
	/// </summary>
	/// <param name="path">The path, checked.</param>
	/// <param name="format">The format, checked.</param>
	/// <param name="defaultValue">The default.</param>
	private Placeholder(string path, string? format, string? defaultValue)
	{
		this.Path = path;
		this.Format = format;
		this.Default = defaultValue;
	}

	/// <summary>
	/// Gets the path of the value in the model.
	/// </summary>
	public string Path { get; }

	/// <summary>
	/// Gets the .NET format the value is formatted with, or <see langword="null"/> for its own text.
	/// </summary>
	public string? Format { get; }

	/// <summary>
	/// Gets the text printed when the value is missing, or <see langword="null"/> for nothing.
	/// </summary>
	public string? Default { get; }

	/// <summary>
	/// Makes a placeholder.
	/// </summary>
	/// <param name="path">The path of the value in the model, such as <c>Customer.Name</c>.</param>
	/// <param name="format">A .NET format, such as <c>d</c> or <c>C</c>, or <see langword="null"/>.</param>
	/// <param name="defaultValue">The text printed when the value is missing, or <see langword="null"/> for
	/// nothing.</param>
	/// <returns>The placeholder.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The path isn't one, or the format is longer than
	/// <see cref="MaxFormatLength"/>, holds <c>}}</c>, ends with <c>}</c>, which a template's text would read as the
	/// placeholder's end, or asks for a precision of more than two digits, such as
	/// <c>F100</c>.</exception>
	public static Placeholder For(string path, string? format = null, string? defaultValue = null)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (PlaceholderPath.Parse(path) is null)
		{
			throw new ArgumentException(ExceptionMessages.FormatPlaceholderPathInvalid(path), nameof(path));
		}

		if (format is not null
			  && (format.Length == 0
			       || format.Length > Placeholder.MaxFormatLength
				   || format.Contains("}}", StringComparison.Ordinal)
				   || format.EndsWith('}')))
		{
			throw new ArgumentException(ExceptionMessages.FormatPlaceholderFormatInvalid(format, Placeholder.MaxFormatLength), nameof(format));
		}

		// A standard format's precision, such as F999999999, would make text of up to a billion digits
		if (format is not null && FormatLimits.HasLargePrecision(format))
		{
			throw new ArgumentException(ExceptionMessages.FormatPlaceholderFormatPrecision(format, FormatLimits.MaxPrecisionDigits), nameof(format));
		}

		return new Placeholder(path, format, defaultValue);
	}

	/// <summary>
	/// Gives the placeholder as a template's JSON writes it in text: <c>{{Path:format}}</c>.
	/// </summary>
	/// <returns>The text.</returns>
	public override string ToString()
	{
		return "{{" + this.Path + (this.Format is null ? string.Empty : ":" + this.Format) + "}}";
	}
}
