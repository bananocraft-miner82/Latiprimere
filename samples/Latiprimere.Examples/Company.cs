namespace LatiprimereExamples;

/// <summary>
/// A company that sends an <see cref="Invoice"/>.
/// </summary>
/// <param name="Name">Its name.</param>
/// <param name="Street">The street.</param>
/// <param name="City">The town or city.</param>
/// <param name="Postcode">The postcode.</param>
/// <param name="Country">The country.</param>
/// <param name="Email">Where to write to it.</param>
/// <param name="VatNumber">Its VAT number.</param>
/// <param name="BankAccount">The account it's paid to.</param>
internal sealed record Company(string Name, string Street, string City, string Postcode, string Country, string Email, string VatNumber, string BankAccount);
