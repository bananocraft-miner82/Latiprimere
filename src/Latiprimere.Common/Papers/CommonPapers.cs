namespace Latiprimere;

/// <summary>
/// The paper sizes people use, for a device that lists none.
/// </summary>
internal static class CommonPapers
{
	/// <summary>Gets the sizes, the most usual first.</summary>
	internal static IReadOnlyList<MediaSize> Sizes { get; } =
	[
		MediaSize.A4, MediaSize.Letter, MediaSize.A3, MediaSize.A5, MediaSize.A6, MediaSize.Legal, MediaSize.Tabloid,
		MediaSize.Executive, MediaSize.EnvelopeDL, MediaSize.EnvelopeC5, MediaSize.Envelope10, MediaSize.Photo4x6,
		MediaSize.Photo5x7
	];
}
