namespace Latiprimere.Documents.Commands;

/// <summary>
/// The code page an <see cref="EscPosReceipt"/>'s text is encoded in, chosen on the printer with <c>ESC t</c>. Most
/// receipt printers have no UTF-8, so a character outside the code page can't be printed.
/// </summary>
/// <remarks>
/// The numbers <c>ESC t</c> takes are Epson's; other makers' printers may number their tables differently, in which
/// case choose the table with <see cref="EscPosReceipt.Raw"/> after the receipt starts.
/// </remarks>
public enum EscPosCodePage
{
	/// <summary>PC437, the printer's default on most models: English, with box-drawing characters.</summary>
	Pc437 = 437,

	/// <summary>PC850, Western European.</summary>
	Pc850 = 850,

	/// <summary>PC852, Central European.</summary>
	Pc852 = 852,

	/// <summary>PC858, Western European with the euro sign.</summary>
	Pc858 = 858,

	/// <summary>PC860, Portuguese.</summary>
	Pc860 = 860,

	/// <summary>PC863, Canadian French.</summary>
	Pc863 = 863,

	/// <summary>PC865, Nordic.</summary>
	Pc865 = 865,

	/// <summary>PC866, Cyrillic.</summary>
	Pc866 = 866,

	/// <summary>Windows-1252, Western European with the euro sign.</summary>
	Windows1252 = 1252,
}
