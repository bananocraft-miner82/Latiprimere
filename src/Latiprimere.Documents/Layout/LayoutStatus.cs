namespace Latiprimere.Documents.Layout;

/// <summary>
/// How an element went in the space it was given.
/// </summary>
internal enum LayoutStatus
{
	/// <summary>All of it was placed.</summary>
	Complete,

	/// <summary>Part of it was placed; the rest goes on the next page, from <see cref="LayoutResult.Resume"/>.</summary>
	Partial,

	/// <summary>None of it fits; nothing was placed.</summary>
	NothingFits,
}
