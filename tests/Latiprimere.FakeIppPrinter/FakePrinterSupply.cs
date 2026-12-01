using System.Globalization;

namespace Latiprimere.FakeIppPrinter;

/// <summary>
/// A supply the fake printer reports in <c>printer-supply</c> and <c>printer-supply-description</c>, as
/// <c>ippeveprinter</c> reports its own (ADR 0066).
/// </summary>
public sealed record FakePrinterSupply
{
	/// <summary>Gets the supply's description, such as "Black Toner".</summary>
	public required string Description { get; init; }

	/// <summary>Gets its Printer MIB type, such as <c>toner</c> or <c>wasteToner</c>.</summary>
	public required string Type { get; init; }

	/// <summary>Gets its level, in percent.</summary>
	public int Level { get; init; }

	/// <summary>Gets a value indicating whether it fills as the printer works, such as a waste tank.</summary>
	public bool IsReceptacle { get; init; }

	/// <summary>Gets its colorant's name, such as <c>black</c>, or <c>unknown</c>.</summary>
	public string Colorant { get; init; } = "unknown";

	/// <summary>
	/// Writes the supply as a <c>printer-supply</c> value.
	/// </summary>
	/// <param name="index">Its place among the printer's supplies, from 1.</param>
	/// <returns>The value, such as <c>index=1;class=supplyThatIsConsumed;type=toner;…</c>.</returns>
	public string ToAttributeValue(int index)
	{
		string supplyClass = this.IsReceptacle ? "receptacleThatIsFilled" : "supplyThatIsConsumed";

		return string.Create
		(
			CultureInfo.InvariantCulture,
			$"index={index};class={supplyClass};type={this.Type};unit=percent;maxcapacity=100;level={this.Level};colorantname={this.Colorant};"
		);
	}
}
