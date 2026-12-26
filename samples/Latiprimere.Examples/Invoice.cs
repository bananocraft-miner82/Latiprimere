using System;
using System.Collections.Generic;
using System.Linq;

namespace LatiprimereExamples;

/// <summary>
/// An invoice, printed from a template. It works out its own totals, so a template only says where they go.
/// </summary>
/// <param name="Number">The invoice's number.</param>
/// <param name="Date">When it was sent.</param>
/// <param name="DueDate">When it's to be paid by.</param>
/// <param name="Seller">Who sends it.</param>
/// <param name="Customer">Who it's for.</param>
/// <param name="Lines">What was sold.</param>
/// <param name="VatRate">The rate of VAT, such as 0.20 for 20%.</param>
/// <param name="PaymentTerms">How it's to be paid.</param>
internal sealed record Invoice(string Number, DateTime Date, DateTime DueDate, Company Seller, Address Customer, IReadOnlyList<InvoiceLine> Lines, decimal VatRate, string PaymentTerms)
{
	/// <summary>Gets what the lines come to, without VAT.</summary>
	public decimal Subtotal
	{
		get
		{
			return this.Lines.Sum(line => line.Amount);
		}
	}

	/// <summary>Gets the VAT, to the penny.</summary>
	public decimal Vat
	{
		get
		{
			return Math.Round(this.Subtotal * this.VatRate, 2, MidpointRounding.AwayFromZero);
		}
	}

	/// <summary>Gets what's to be paid.</summary>
	public decimal Total
	{
		get
		{
			return this.Subtotal + this.Vat;
		}
	}
}
