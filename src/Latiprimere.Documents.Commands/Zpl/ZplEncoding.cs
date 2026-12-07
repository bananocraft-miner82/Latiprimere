namespace Latiprimere.Documents.Commands;

/// <summary>
/// How a <see cref="ZplLabel"/>'s text is encoded, set at the start of the label with <c>^CI</c>.
/// </summary>
public enum ZplEncoding
{
	/// <summary>
	/// UTF-8 (<c>^CI28</c>): any character the printer's font has. Older firmware doesn't take it; use
	/// <see cref="Cp850"/> there.
	/// </summary>
	Utf8 = 0,

	/// <summary>Zebra's code page 850 (<c>^CI13</c>), Western European characters, for older printers.</summary>
	Cp850 = 1,

	/// <summary>Zebra's code page 1252 (<c>^CI27</c>), Western European characters with the euro sign.</summary>
	Windows1252 = 2,
}
