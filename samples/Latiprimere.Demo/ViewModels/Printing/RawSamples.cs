using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The raw printer-language samples built into the demo, as embedded resources.
/// </summary>
internal static class RawSamples
{
	/// <summary>The ZPL label's resource name.</summary>
	public const string ZplLabel = "Latiprimere.Demo.Samples.label.zpl";

	/// <summary>The ESC/POS receipt's resource name.</summary>
	public const string EscPosReceipt = "Latiprimere.Demo.Samples.receipt.escpos";

	/// <summary>Gets the choices: a file of the user's own, or one of the samples.</summary>
	public static IReadOnlyList<OptionChoice> Choices { get; } =
	[
		new OptionChoice(DemoStrings.RawFromFile, null),
		new OptionChoice(DemoStrings.RawSampleZpl, RawSamples.ZplLabel),
		new OptionChoice(DemoStrings.RawSampleEscPos, RawSamples.EscPosReceipt),
	];

	/// <summary>
	/// Reads a sample.
	/// </summary>
	/// <param name="resourceName">The sample's resource name.</param>
	/// <returns>Its bytes.</returns>
	public static byte[] Read(string resourceName)
	{
		using Stream stream = typeof(RawSamples).Assembly.GetManifestResourceStream(resourceName)
			?? throw new InvalidOperationException(resourceName);
		using MemoryStream bytes = new MemoryStream();

		stream.CopyTo(bytes);

		return bytes.ToArray();
	}
}
