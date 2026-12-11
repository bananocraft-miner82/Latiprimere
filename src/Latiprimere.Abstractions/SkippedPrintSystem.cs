namespace Latiprimere;

/// <summary>
/// A print system a listing of printers left out because it failed, such as a CUPS server that didn't answer.
/// </summary>
public sealed record SkippedPrintSystem
{
	/// <summary>
	/// Gets the print system's name, such as "CUPS" or "Windows", as <see cref="IPrintSystem.Name"/> gives it: the
	/// name its printers have in <see cref="PrinterInfo.PrintSystemName"/>.
	/// </summary>
	public required string PrintSystemName { get; init; }

	/// <summary>
	/// Gets why it failed. Its message says what went wrong, in a sentence that can be shown to people.
	/// </summary>
	public required PrintException Exception { get; init; }
}
