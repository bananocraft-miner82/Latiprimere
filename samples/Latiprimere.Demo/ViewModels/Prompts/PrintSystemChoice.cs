using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Prompts;

/// <summary>
/// Where a password or a trusted certificate goes: the CUPS server, network printers, or Windows' PDFs over IPP.
/// </summary>
/// <param name="Scope">Where it goes.</param>
/// <param name="Label">What the prompt calls it.</param>
internal sealed record PrintSystemChoice(PrintSystemScope Scope, string Label)
{
	private const string CupsName = "CUPS";       // CUPS's name, as its printers give it
	private const string IppName = "IPP";         // Network printers' print system's name
	private const string WindowsName = "Windows"; // The Windows spooler's name

	/// <summary>Gets every choice, in the order the prompts list them.</summary>
	public static IReadOnlyList<PrintSystemChoice> All { get; } =
	[
		new PrintSystemChoice(PrintSystemScope.IppPrinters, DemoStrings.ScopeIppPrinters),
		new PrintSystemChoice(PrintSystemScope.CupsServer, DemoStrings.ScopeCupsServer),
		new PrintSystemChoice(PrintSystemScope.WindowsIpp, DemoStrings.ScopeWindowsIpp),
	];

	/// <summary>
	/// Gives the choice for a print system, by the name its printers give it.
	/// </summary>
	/// <param name="printSystemName">The print system's name, such as "IPP", or null.</param>
	/// <returns>Its choice, or null when the name isn't known.</returns>
	public static PrintSystemChoice? For(string? printSystemName)
	{
		PrintSystemScope? scope = printSystemName switch
		{
			PrintSystemChoice.CupsName => PrintSystemScope.CupsServer,
			PrintSystemChoice.IppName => PrintSystemScope.IppPrinters,
			PrintSystemChoice.WindowsName => PrintSystemScope.WindowsIpp,
			_ => null,
		};

		return scope == null ? null : PrintSystemChoice.All.First(choice => choice.Scope == scope);
	}
}
