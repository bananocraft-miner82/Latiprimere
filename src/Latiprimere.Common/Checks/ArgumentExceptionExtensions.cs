using System.Runtime.CompilerServices;

namespace Latiprimere;

/// <summary>
/// Argument checks that .NET doesn't have, added to its own exception types so they read like its <c>ThrowIf</c>
/// methods. Each throws itself, so the top frame of a stack trace names the check.
/// </summary>
internal static class ArgumentExceptionExtensions
{
	/// <summary>
	/// Checks added to <see cref="ArgumentOutOfRangeException"/>.
	/// </summary>
	extension(ArgumentOutOfRangeException)
	{
		/// <summary>
		/// Throws if <paramref name="value"/> isn't a value its enum defines, such as a cast integer.
		/// </summary>
		/// <remarks>
		/// A combination of a <see cref="FlagsAttribute"/> enum's values is refused unless the enum names it, so a flags
		/// enum needs a check of its own.
		/// </remarks>
		/// <typeparam name="TEnum">The enum.</typeparam>
		/// <param name="value">The value.</param>
		/// <param name="paramName">
		/// The name of the parameter or setting. Inside an <c>init</c> accessor the default is <c>value</c>, so a setting
		/// passes its own name.
		/// </param>
		/// <exception cref="ArgumentOutOfRangeException">The enum doesn't define <paramref name="value"/>.</exception>
		public static void ThrowIfUndefined<TEnum>(TEnum value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
			where TEnum : struct, Enum
		{
			if (!Enum.IsDefined(value))
			{
				throw new ArgumentOutOfRangeException(paramName, value, null);
			}
		}

		/// <summary>
		/// Throws if <paramref name="value"/> is NaN or infinite.
		/// </summary>
		/// <param name="value">The number.</param>
		/// <param name="paramName">The name of the parameter, by default the expression passed.</param>
		/// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> isn't finite.</exception>
		public static void ThrowIfNotFinite(double value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
		{
			if (!double.IsFinite(value))
			{
				throw new ArgumentOutOfRangeException(paramName, value, null);
			}
		}

		/// <summary>
		/// Throws if any of <paramref name="values"/> is NaN or infinite, naming the first such, before a caller acts on
		/// any of them: the PDF writer checks an operator's numbers so a page is never left part way through one.
		/// </summary>
		/// <param name="paramName">The name of the parameter to name, such as the first of the numbers.</param>
		/// <param name="values">The numbers.</param>
		/// <exception cref="ArgumentOutOfRangeException">One of <paramref name="values"/> isn't finite.</exception>
		public static void ThrowIfAnyNotFinite(string? paramName, params ReadOnlySpan<double> values)
		{
			foreach (double value in values)
			{
				if (!double.IsFinite(value))
				{
					throw new ArgumentOutOfRangeException(paramName, value, null);
				}
			}
		}

		/// <summary>
		/// Throws if <paramref name="value"/> isn't more than 0 and finite, as a size must be.
		/// </summary>
		/// <param name="value">The number.</param>
		/// <param name="paramName">The name of the parameter, by default the expression passed.</param>
		/// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is 0 or less, NaN or
		/// infinite.</exception>
		public static void ThrowIfNotPositive(double value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
		{
			if (!double.IsFinite(value) || value <= 0)
			{
				throw new ArgumentOutOfRangeException(paramName, value, null);
			}
		}

		/// <summary>
		/// Throws if <paramref name="value"/> isn't from 0 to 1, as a colour's component must be.
		/// </summary>
		/// <param name="value">The number.</param>
		/// <param name="paramName">The name of the parameter, by default the expression passed.</param>
		/// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is less than 0, more than 1 or
		/// NaN.</exception>
		public static void ThrowIfNotComponent(double value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
		{
			if (!double.IsFinite(value) || value < 0 || value > 1)
			{
				throw new ArgumentOutOfRangeException(paramName, value, null);
			}
		}
	}

	/// <summary>
	/// Checks added to <see cref="ArgumentException"/>.
	/// </summary>
	extension(ArgumentException)
	{
		/// <summary>
		/// Throws if <paramref name="text"/> has a control character, which would print as nothing or as something
		/// else, or reach a printer's logs as a line break or an escape sequence.
		/// </summary>
		/// <param name="text">The text.</param>
		/// <param name="message">
		/// Makes the message from the first control character found, so each library uses its own messages, and text
		/// that mustn't be repeated, such as a PIN, isn't. It's called only for a character refused.
		/// </param>
		/// <param name="allowLineFeeds">Whether a line feed is allowed. A carriage return never is.</param>
		/// <param name="paramName">The name of the parameter, by default the expression passed.</param>
		/// <exception cref="ArgumentException"><paramref name="text"/> has a control character.</exception>
		public static void ThrowIfControlCharacter(string text, Func<char, string> message, bool allowLineFeeds = false, [CallerArgumentExpression(nameof(text))] string? paramName = null)
		{
			foreach (char character in text)
			{
				if (char.IsControl(character) && !(allowLineFeeds && character == '\n'))
				{
					throw new ArgumentException(message(character), paramName);
				}
			}
		}
	}
}
