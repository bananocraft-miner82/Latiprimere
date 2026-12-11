namespace Latiprimere;

/// <summary>
/// Enumerates the orientations in which pages can be printed.
/// </summary>
/// <remarks>
/// Later versions may add orientations. Treat one you don't know as <see cref="PrinterDefault"/>, as print systems
/// do. Where Latiprimere lays the pages out itself, as for images, text and the Windows spooler, it turns them
/// itself, whatever the printer lists; a PDF sent to a printer as it is is turned only if the printer lists the
/// orientation.
/// </remarks>
public enum PageOrientation
{
	/// <summary>
	/// Use the printer's default setting, or the orientation in the document itself.
	/// </summary>
	PrinterDefault = 0,

	/// <summary>
	/// Print with the long edge of the page vertical.
	/// </summary>
	Portrait = 1,

	/// <summary>
	/// Print with the long edge of the page horizontal: the content turned a quarter, anticlockwise as IPP defines
	/// it, its top along the paper's left edge.
	/// </summary>
	/// <remarks>A Windows driver turns it whichever way it turns landscape, which for some drivers is clockwise.</remarks>
	Landscape = 2,

	/// <summary>
	/// Print with the long edge of the page horizontal, the other way round from <see cref="Landscape"/>: as IPP
	/// defines it, the content turned a quarter clockwise, its top along the paper's right edge.
	/// </summary>
	/// <remarks>IPP's <c>reverse-landscape</c>. On Windows it is the driver's landscape upside down, so always the
	/// other way from <see cref="Landscape"/> on the same printer.</remarks>
	ReverseLandscape = 3,

	/// <summary>
	/// Print with the long edge of the page vertical, upside down.
	/// </summary>
	/// <remarks>IPP's <c>reverse-portrait</c>: for labels that come out upside down for how they are fed or
	/// applied, or envelopes fed flap first.</remarks>
	ReversePortrait = 4,
}
