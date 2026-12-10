namespace Latiprimere.Documents.Elements;

/// <summary>
/// How a row item's or a table column's width is found.
/// </summary>
public enum ItemSizing
{
	/// <summary>A share of the width the fixed and automatic ones leave.</summary>
	Relative = 0,

	/// <summary>A width given.</summary>
	Fixed = 1,

	/// <summary>As wide as the content.</summary>
	Auto = 2,
}
