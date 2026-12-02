using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.ViewModels.Prompts;

/// <summary>
/// Adds a network printer by its URI, as <c>IppNetworkOptions.PrinterUris</c> takes it, turns network printers on,
/// and chooses it on the Printers page once the print systems are built again (ADR 0068, "DA-5 in detail",
/// decision 4).
/// </summary>
internal sealed partial class AddPrinterPromptViewModel : PromptViewModel
{
	private const string IppIdPrefix = "ipp:"; // What a network printer's ID starts with, before its URI

	private readonly SettingsChanges changes; // Saves the URI and builds the print systems again

	/// <summary>
	/// Initialises a new instance of the <see cref="AddPrinterPromptViewModel"/> class.
	/// </summary>
	/// <param name="changes">Saves the URI and builds the print systems again.</param>
	/// <param name="close">Closes the prompt.</param>
	public AddPrinterPromptViewModel(SettingsChanges changes, Action close)
		: base(DemoStrings.AddPrinterPromptTitle, DemoStrings.AddPrinterConfirm, close)
	{
		ArgumentNullException.ThrowIfNull(changes);

		this.changes = changes;
	}

	/// <summary>Gets or sets the printer's URI, as typed.</summary>
	[ObservableProperty]
	public partial string UriText { get; set; } = string.Empty;

	/// <summary>
	/// Gives the ID a network printer added by its URI has.
	/// </summary>
	/// <param name="uri">Its URI.</param>
	/// <returns>Its ID.</returns>
	internal static string PrinterIdFor(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		return AddPrinterPromptViewModel.IppIdPrefix + uri.AbsoluteUri;
	}

	/// <inheritdoc/>
	protected override async Task<string?> ConfirmCoreAsync(CancellationToken cancellationToken)
	{
		OptionsCheck read = new OptionsCheck();

		if (read.ReadPrinterUri(SettingsField.IppPrinterUris, this.UriText) is not Uri uri)
		{
			return PromptViewModel.FirstError(read);
		}

		DemoSettings current = this.changes.Current;
		bool added = current.Ipp.PrinterUris.Any(saved => Uri.TryCreate(saved.Trim(), UriKind.Absolute, out Uri? existing) && existing == uri);

		DemoSettings next = current with
		{
			PrintSystems = current.PrintSystems with { UseIpp = true },
			Ipp = added ? current.Ipp : current.Ipp with { PrinterUris = [.. current.Ipp.PrinterUris, uri.AbsoluteUri] },
			LastPrinterId = AddPrinterPromptViewModel.PrinterIdFor(uri),
		};

		return PromptViewModel.FirstError(await this.changes.ApplyAsync(next, cancellationToken));
	}
}
