namespace Latiprimere;

/// <summary>
/// What a job's pages hold, so the printer renders them to suit, as IPP's <c>print-content-optimize</c> has it.
/// </summary>
public enum ContentOptimization
{
	/// <summary>Use the printer's default.</summary>
	PrinterDefault = 0,

	/// <summary>The printer decides from what it finds on each page.</summary>
	Auto = 1,

	/// <summary>Text, kept sharp.</summary>
	Text = 2,

	/// <summary>Drawings and charts, with solid areas of colour.</summary>
	Graphics = 3,

	/// <summary>Text and drawings together, as in most office documents.</summary>
	TextAndGraphics = 4,

	/// <summary>Photographs, with smooth shades of colour.</summary>
	Photo = 5,
}
