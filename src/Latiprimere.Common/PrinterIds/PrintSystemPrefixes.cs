namespace Latiprimere;

/// <summary>
/// What the ID of a print system's printers starts with, and the key of a setting only it reads
/// (<see cref="PrintOptions.VendorOptions"/>).
/// </summary>
internal static class PrintSystemPrefixes
{
	/// <summary>A printer reached directly over IPP; as a setting's key, every print system that speaks IPP.</summary>
	internal const string Ipp = "ipp:";

	/// <summary>A CUPS queue.</summary>
	internal const string Cups = "cups:";

	/// <summary>A Windows queue.</summary>
	internal const string Windows = "windows:";
}
