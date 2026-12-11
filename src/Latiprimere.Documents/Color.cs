using System.Globalization;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents;

/// <summary>
/// A colour, in red, green and blue from 0 to 255 (ADR 0078, D5). A colour whose three are equal is a grey, which a
/// PDF names as one, so a printer prints it with black alone.
/// </summary>
/// <param name="Red">Its red, from 0 to 255.</param>
/// <param name="Green">Its green, from 0 to 255.</param>
/// <param name="Blue">Its blue, from 0 to 255.</param>
public readonly record struct Color(byte Red, byte Green, byte Blue)
{
	/// <summary>Gets black.</summary>
	public static Color Black
	{
		get
		{
			return new Color(0, 0, 0);
		}
	}

	/// <summary>Gets white.</summary>
	public static Color White
	{
		get
		{
			return new Color(255, 255, 255);
		}
	}

	/// <summary>
	/// Gets a value indicating whether the colour is a grey: black, white, or a shade between, with its red, green and
	/// blue equal.
	/// </summary>
	public bool IsGray
	{
		get
		{
			return this.Red == this.Green && this.Green == this.Blue;
		}
	}

	/// <summary>
	/// Makes a colour from its red, green and blue.
	/// </summary>
	/// <param name="red">Its red, from 0 to 255.</param>
	/// <param name="green">Its green, from 0 to 255.</param>
	/// <param name="blue">Its blue, from 0 to 255.</param>
	/// <returns>The colour.</returns>
	public static Color FromRgb(byte red, byte green, byte blue)
	{
		return new Color(red, green, blue);
	}

	/// <summary>
	/// Makes a grey.
	/// </summary>
	/// <param name="level">How light it is, from 0, black, to 255, white.</param>
	/// <returns>The grey.</returns>
	public static Color FromGray(byte level)
	{
		return new Color(level, level, level);
	}

	/// <summary>
	/// Makes a colour from hexadecimal, as web pages give them.
	/// </summary>
	/// <param name="hex">Six digits, red, green and blue, such as <c>#1F4E79</c>, or three, such as <c>#F80</c>
	/// for <c>#FF8800</c>, with or without the <c>#</c>.</param>
	/// <returns>The colour.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="hex"/> is <see langword="null"/>.</exception>
	/// <exception cref="FormatException"><paramref name="hex"/> isn't a colour in that form.</exception>
	public static Color FromHex(string hex)
	{
		ArgumentNullException.ThrowIfNull(hex);

		ReadOnlySpan<char> digits = hex.AsSpan().Trim();
		digits = digits.StartsWith('#') ? digits[1..] : digits;

		if (digits.Length is 3 or 6 && int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value))
		{
			return digits.Length == 6
				? new Color((byte)(value >> 16), (byte)(value >> 8), (byte)value)
				: new Color((byte)(((value >> 8) & 0xF) * 17), (byte)(((value >> 4) & 0xF) * 17), (byte)((value & 0xF) * 17));
		}

		throw new FormatException(ExceptionMessages.FormatColorHexInvalid(hex));
	}

	/// <summary>
	/// Writes the colour in hexadecimal.
	/// </summary>
	/// <returns>Such as <c>#1F4E79</c>.</returns>
	public string ToHex()
	{
		return string.Create(CultureInfo.InvariantCulture, $"#{this.Red:X2}{this.Green:X2}{this.Blue:X2}");
	}

	/// <summary>
	/// Describes the colour, in hexadecimal.
	/// </summary>
	/// <returns>Such as <c>#1F4E79</c>.</returns>
	public override string ToString()
	{
		return this.ToHex();
	}
}
