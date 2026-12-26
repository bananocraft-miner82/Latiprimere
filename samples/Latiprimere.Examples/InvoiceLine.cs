namespace LatiprimereExamples;

/// <summary>
/// A line of an <see cref="Invoice"/>.
/// </summary>
/// <param name="Description">What was sold.</param>
/// <param name="Quantity">How many.</param>
/// <param name="UnitPrice">The price of one, without VAT.</param>
internal sealed record InvoiceLine(string Description, int Quantity, decimal UnitPrice)
{
	/// <summary>Gets what the line comes to, without VAT.</summary>
	public decimal Amount
	{
		get
		{
			return this.Quantity * this.UnitPrice;
		}
	}
}
