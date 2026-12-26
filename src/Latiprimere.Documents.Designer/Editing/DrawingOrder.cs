namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Where an item goes in the order a panel's placed items are drawn, later ones over earlier ones (ADR 0081, D7 as
/// amended on 2026-12-20, the Panel).
/// </summary>
internal enum DrawingOrder
{
	/// <summary>Over all the others.</summary>
	ToFront = 0,

	/// <summary>Over the next one.</summary>
	Forward = 1,

	/// <summary>Under the one before.</summary>
	Backward = 2,

	/// <summary>Under all the others.</summary>
	ToBack = 3,
}
