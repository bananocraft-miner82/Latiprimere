using System.Text;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The encodings a text file can be read in. Windows-1252 comes from .NET's code page provider, registered here.
/// </summary>
internal static class TextEncodings
{
	private const int Windows1252 = 1252; // Western European, as Windows writes it

	/// <summary>
	/// Initialises static members of the <see cref="TextEncodings"/> class, registering the code page provider.
	/// </summary>
	static TextEncodings()
	{
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

		TextEncodings.Choices =
		[
			new OptionChoice(DemoStrings.EncodingUtf8, Encoding.UTF8),
			new OptionChoice(DemoStrings.EncodingUtf16, Encoding.Unicode),
			new OptionChoice(DemoStrings.EncodingWindows1252, Encoding.GetEncoding(TextEncodings.Windows1252)),
			new OptionChoice(DemoStrings.EncodingLatin1, Encoding.Latin1),
		];
	}

	/// <summary>Gets the encodings offered, UTF-8 first.</summary>
	public static IReadOnlyList<OptionChoice> Choices { get; }
}
