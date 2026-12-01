using System;
using System.Linq;
using System.Threading.Tasks;
using Latiprimere;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Reading printer capabilities".
/// </summary>
internal static class ReadingCapabilities
{
	/// <summary>
	/// Shows what a printer reports it can do.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <returns>A task that completes when the capabilities have been shown.</returns>
	public static async Task ShowAsync(IPrinter printer)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

		Console.WriteLine($"Paper sizes:   {string.Join(", ", capabilities.MediaSizes.Select(size => size.DisplayName))}");
		Console.WriteLine($"Default paper: {capabilities.DefaultMediaSize?.DisplayName ?? "not reported"}");
		Console.WriteLine($"Sides:         {string.Join(", ", capabilities.DuplexModes)}");
		Console.WriteLine($"Colour:        {string.Join(", ", capabilities.ColorModes)}");
		Console.WriteLine($"Orientations:  {string.Join(", ", capabilities.Orientations)}");
		Console.WriteLine($"Trays:         {string.Join(", ", capabilities.InputTrays.Select(tray => tray.Name))}");
		Console.WriteLine($"Most copies:   {(capabilities.MaxCopies is int maxCopies ? $"{maxCopies}" : "not reported")}");
	}

	/// <summary>
	/// Chooses options a printer can carry out: two-sided only if it reports it can, and no more copies than its
	/// limit.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="copiesWanted">How many copies the user asked for.</param>
	/// <returns>The options to print with.</returns>
	public static async Task<PrintOptions> ChooseOptionsAsync(IPrinter printer, int copiesWanted)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

		// An empty list means the printer didn't say, so leave the choice to the printer
		DuplexMode duplex = capabilities.DuplexModes.Contains(DuplexMode.LongEdge)
			? DuplexMode.LongEdge
			: DuplexMode.PrinterDefault;

		int copies = capabilities.MaxCopies is int maxCopies ? Math.Min(copiesWanted, maxCopies) : copiesWanted;

		return new PrintOptions { Copies = copies, Duplex = duplex };
	}

	/// <summary>
	/// Chooses A4 paper and monochrome printing, each only if the printer reports it.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <returns>The options to print with.</returns>
	public static async Task<PrintOptions> ChoosePaperAndColourAsync(IPrinter printer)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

		// A4 is built in; compare sizes by Name, as drivers give them their own display names. Null leaves the printer's
		// default paper
		MediaSize? a4 = capabilities.MediaSizes.Any(size => size.Name == MediaSize.A4.Name) ? MediaSize.A4 : null;

		ColorMode colorMode = capabilities.ColorModes.Contains(ColorMode.Monochrome)
			? ColorMode.Monochrome
			: ColorMode.PrinterDefault;

		return new PrintOptions { MediaSize = a4, ColorMode = colorMode };
	}

	/// <summary>
	/// Chooses how to print a photo: to the edge of the paper where the printer can, and otherwise fitted within what
	/// it can print.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="photoPaper">The paper, one of the printer's sizes.</param>
	/// <returns>The options to print with.</returns>
	public static async Task<PrintOptions> ChoosePhotoOptionsAsync(IPrinter printer, MediaSize photoPaper)
	{
		// Where the printer can print on this paper; null if it doesn't say
		PrintableArea? area = await printer.GetPrintableAreaAsync(photoPaper);

		if (area?.CanPrintBorderless == true)
		{
			// Covers the paper, cutting off what overhangs, and the printer prints it to the edge
			return new PrintOptions { MediaSize = photoPaper, Borderless = true, Scaling = ScalingMode.Fill };
		}

		// Fitted within the printer's margins, or 5 mm where they are smaller
		return new PrintOptions { MediaSize = photoPaper, Scaling = ScalingMode.Fit };
	}
}
