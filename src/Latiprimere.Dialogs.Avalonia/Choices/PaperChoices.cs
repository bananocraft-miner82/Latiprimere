using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// Makes the paper sizes to choose from: the printer's own, or the common ones, and a size typed in where the printer
/// takes custom sizes.
/// </summary>
internal static class PaperChoices
{
	/// <summary>
	/// Makes the paper size. It is offered even when there is one size, as people look for it.
	/// </summary>
	/// <param name="setup">What the form is made from.</param>
	/// <param name="placement">What becomes of the paper size on this printer.</param>
	/// <returns>The setting, and whether the printer can take the app's size, as it can when there is none.</returns>
	public static (PaperOption Paper, bool IsAvailable) Make(PrintFormSetup setup, OptionPlacement placement)
	{
		ArgumentNullException.ThrowIfNull(setup);

		PrinterCapabilities capabilities = setup.Capabilities;
		IReadOnlyList<MediaSizeRange> ranges = capabilities.CustomMediaSizes;
		MediaSize? start = placement == OptionPlacement.LeftOut ? null : setup.Start.MediaSize;
		List<Choice> choices = [new Choice(OptionNames.NamePrinterDefault(capabilities.DefaultMediaSize?.DisplayName), null)];

		if (placement == OptionPlacement.Offered)
		{
			choices.AddRange(PrinterChoices.ListPaper(capabilities).Select(PaperChoices.MakeChoice));
		}

		Choice? custom = placement == OptionPlacement.Offered && ranges.Count > 0
			? new Choice(DialogStrings.PaperCustom, PaperOption.CustomSize)
			: null;

		Choice? selected = choices[0];

		if (start is not null)
		{
			selected = choices.FirstOrDefault(choice => choice.Value is MediaSize size && size.Name == start.Name);

			// A size that isn't listed is typed in where the printer takes it, and otherwise offered only if the printer
			// doesn't say which it takes
			if (selected is null && custom is not null && ranges.Any(range => range.Contains(start)))
			{
				selected = custom;
			}
			else if (selected is null && (placement == OptionPlacement.Fixed || (capabilities.MediaSizes.Count == 0 && ranges.Count == 0)))
			{
				selected = PaperChoices.MakeChoice(start);
				choices.Add(selected);
			}
		}

		if (custom is not null)
		{
			choices.Add(custom);
		}

		MediaSize? typed = custom is not null && ReferenceEquals(selected, custom) ? start : null;

		return (new PaperOption(placement, choices, selected ?? choices[0], ranges, typed), selected is not null);
	}

	/// <summary>
	/// Makes the choice for a size.
	/// </summary>
	/// <param name="size">The size.</param>
	/// <returns>The choice.</returns>
	private static Choice MakeChoice(MediaSize size)
	{
		return new Choice(size.DisplayName, size);
	}
}
