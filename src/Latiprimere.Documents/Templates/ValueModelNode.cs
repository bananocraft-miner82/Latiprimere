using System.Globalization;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// A value: text, a number, a date, a flag, or anything else printed by its text.
/// </summary>
/// <param name="value">The value.</param>
internal sealed class ValueModelNode(object value) : ModelNode
{
	/// <inheritdoc/>
	public override bool IsTruthy
	{
		get
		{
			return value switch
			{
				bool flag     => flag,
				string text   => text.Length > 0,
				_             => true,
			};
		}
	}

	/// <inheritdoc/>
	public override string? ToText(string? format, CultureInfo culture)
	{
		return value switch
		{
			string text            => text,
			IFormattable formattable => formattable.ToString(format, culture),
			_                      => value.ToString(),
		};
	}
}
