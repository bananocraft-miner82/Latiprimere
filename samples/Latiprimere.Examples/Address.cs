namespace LatiprimereExamples;

/// <summary>
/// Where an <see cref="Order"/> goes.
/// </summary>
/// <param name="Name">Who to.</param>
/// <param name="Street">The street.</param>
/// <param name="City">The town or city.</param>
/// <param name="Postcode">The postcode.</param>
/// <param name="Country">The country.</param>
internal sealed record Address(string Name, string Street, string City, string Postcode, string Country);
