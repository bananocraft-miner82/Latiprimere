using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// A printer in the dialog's list.
/// </summary>
internal sealed class PrinterEntry
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterEntry"/> class.
	/// </summary>
	/// <param name="info">The printer.</param>
	/// <param name="isDefault">Whether it is the one marked as the default.</param>
	/// <param name="showsPrintSystem">Whether to say which print system it is from, as another has its name.</param>
	public PrinterEntry(PrinterInfo info, bool isDefault, bool showsPrintSystem)
	{
		ArgumentNullException.ThrowIfNull(info);

		string?[] details =
		[
			isDefault ? DialogStrings.PrinterIsDefault : null,
			PrinterEntry.GetStateName(info.State),
			info.Location,
			showsPrintSystem ? info.PrintSystemName : null
		];

		this.Info = info;
		this.Detail = string.Join(" · ", details.Where(detail => !string.IsNullOrWhiteSpace(detail)));
	}

	/// <summary>Gets the printer.</summary>
	public PrinterInfo Info { get; }

	/// <summary>Gets its name.</summary>
	public string Name
	{
		get
		{
			return this.Info.Name;
		}
	}

	/// <summary>Gets its state and where it is, or empty when it says neither.</summary>
	public string Detail { get; }

	/// <summary>
	/// Makes the list: the default printer first, then the others in the order they were found.
	/// </summary>
	/// <param name="printers">The printers.</param>
	/// <returns>The list.</returns>
	public static IReadOnlyList<PrinterEntry> MakeList(IReadOnlyList<PrinterInfo> printers)
	{
		ArgumentNullException.ThrowIfNull(printers);

		// Each print system may have one; the first is the one IPrinterCatalog gives
		PrinterInfo? first = printers.FirstOrDefault(printer => printer.IsDefault);
		HashSet<string> shared = [.. printers.GroupBy(printer => printer.Name).Where(group => group.Count() > 1).Select(group => group.Key)];

		return
		[
			.. printers
				.OrderByDescending(printer => ReferenceEquals(printer, first))
				.Select(printer => new PrinterEntry(printer, ReferenceEquals(printer, first), shared.Contains(printer.Name)))
		];
	}

	/// <summary>
	/// Gives the name and the detail: a list is searched by how it starts as the user types, and a screen reader says all of
	/// it, so printers of one name can be told apart.
	/// </summary>
	/// <returns>The name, and the detail if there is any.</returns>
	public override string ToString()
	{
		return this.Detail.Length == 0 ? this.Name : $"{this.Name}, {this.Detail}";
	}

	/// <summary>
	/// Names a state.
	/// </summary>
	/// <param name="state">The state.</param>
	/// <returns>Its name, or <see langword="null"/> when it isn't known.</returns>
	private static string? GetStateName(PrinterState state)
	{
		return state switch
		{
			PrinterState.Idle => DialogStrings.PrinterIdle,
			PrinterState.Processing => DialogStrings.PrinterProcessing,
			PrinterState.Stopped => DialogStrings.PrinterStopped,
			_ => null
		};
	}
}
