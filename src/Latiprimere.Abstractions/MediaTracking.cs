namespace Latiprimere;

/// <summary>
/// How a label printer finds where each label starts, as IPP's <c>media-tracking</c> has it.
/// </summary>
public enum MediaTracking
{
	/// <summary>Use the printer's default, as it is set up for the labels loaded.</summary>
	PrinterDefault = 0,

	/// <summary>Continuous media with nothing to find, such as a receipt roll, cut or torn where the job ends.</summary>
	Continuous = 1,

	/// <summary>The gap between labels on their backing.</summary>
	Gap = 2,

	/// <summary>A black mark printed on the back of the media.</summary>
	Mark = 3,

	/// <summary>The web of backing between labels, or a notch or hole in it.</summary>
	Web = 4,
}
