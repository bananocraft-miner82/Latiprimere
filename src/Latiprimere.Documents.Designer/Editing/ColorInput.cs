using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A colour, chosen in a picker or typed in hexadecimal.
/// </summary>
internal sealed class ColorInput : PropertyInput
{
	/// <inheritdoc/>
	public override string? Check(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if (string.IsNullOrWhiteSpace(text))
		{
			return this.IsOptional ? null : DesignerStrings.ValueMissing;
		}

		try
		{
			PropertyValues.ParseColor(text);

			return null;
		}
		catch (FormatException)
		{
			return DesignerStrings.FormatColorInvalid(text.Trim());
		}
	}
}
