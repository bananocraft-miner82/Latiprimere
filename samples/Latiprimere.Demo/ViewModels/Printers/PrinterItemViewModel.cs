using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Presentation;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// A printer in the list, as the listing described it. Its state follows the printer's status while it is chosen.
/// </summary>
internal sealed partial class PrinterItemViewModel : PrinterListEntryViewModel
{
	private const string DetailSeparator = " · "; // Between make and model and location

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterItemViewModel"/> class.
	/// </summary>
	/// <param name="info">The printer, as the listing described it.</param>
	public PrinterItemViewModel(PrinterInfo info)
	{
		ArgumentNullException.ThrowIfNull(info);

		this.Info = info;
		this.State = info.State;
	}

	/// <summary>Gets the printer, as the listing described it.</summary>
	public PrinterInfo Info { get; }

	/// <summary>Gets the printer's ID.</summary>
	public string Id
	{
		get
		{
			return this.Info.Id;
		}
	}

	/// <summary>Gets the printer's name.</summary>
	public string Name
	{
		get
		{
			return this.Info.Name;
		}
	}

	/// <summary>Gets a value indicating whether it is its print system's default printer.</summary>
	public bool IsDefault
	{
		get
		{
			return this.Info.IsDefault;
		}
	}

	/// <summary>Gets its make and model and its location, whichever the print system gave, or an empty string.</summary>
	public string Details
	{
		get
		{
			string?[] details = [this.Info.MakeAndModel, this.Info.Location];

			return string.Join(PrinterItemViewModel.DetailSeparator, details.Where(detail => !string.IsNullOrWhiteSpace(detail)));
		}
	}

	/// <summary>Gets a value indicating whether there are any details to show.</summary>
	public bool HasDetails
	{
		get
		{
			return this.Details.Length > 0;
		}
	}

	/// <inheritdoc/>
	public override bool IsSelectable
	{
		get
		{
			return true;
		}
	}

	/// <summary>Gets or sets the printer's state: as listed, then as its status says while it is chosen.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(StateText))]
	public partial PrinterState State { get; set; }

	/// <summary>Gets the state's name.</summary>
	public string StateText
	{
		get
		{
			return DisplayNames.For(this.State);
		}
	}
}
