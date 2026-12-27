using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The four sides of a margin, a padding or a border, each entered in a number box of its own, or one for all of them.
/// </summary>
internal sealed class EdgesInput : PropertyInput
{
	/// <summary>Gets what each side takes: a length of 0 or more.</summary>
	public NumberInput Side { get; } = NumberInput.Length(isOptional: true);

	/// <inheritdoc/>
	public override string? Limits
	{
		get
		{
			return this.Side.Limits;
		}
	}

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
			PropertyValues.ParseEdges(text);
		}
		catch (FormatException exception)
		{
			return exception.Message;
		}

		return text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(this.Side.Check).FirstOrDefault(why => why is not null);
	}
}
