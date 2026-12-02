using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;

namespace Latiprimere.Demo.ViewModels.Prompts;

/// <summary>
/// The prompt shown over the window, one at a time: signing in or trusting a certificate, offered beside an error,
/// and adding a printer, offered on the Printers page.
/// </summary>
internal sealed partial class PromptHostViewModel : ObservableObject
{
	private readonly SettingsChanges changes;        // Saves what a prompt changes and builds the print systems again
	private readonly ISessionPasswords passwords;    // Where a password given is kept
	private readonly CupsCertificateTrust cupsTrust; // Knows the CUPS server's certificate refused last

	/// <summary>
	/// Initialises a new instance of the <see cref="PromptHostViewModel"/> class.
	/// </summary>
	/// <param name="changes">Saves what a prompt changes and builds the print systems again.</param>
	/// <param name="passwords">Where a password given is kept.</param>
	/// <param name="cupsTrust">Knows the CUPS server's certificate refused last.</param>
	public PromptHostViewModel(SettingsChanges changes, ISessionPasswords passwords, CupsCertificateTrust cupsTrust)
	{
		ArgumentNullException.ThrowIfNull(changes);
		ArgumentNullException.ThrowIfNull(passwords);
		ArgumentNullException.ThrowIfNull(cupsTrust);

		this.changes = changes;
		this.passwords = passwords;
		this.cupsTrust = cupsTrust;
	}

	/// <summary>Gets the prompt shown, or null when there is none.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsOpen))]
	public partial PromptViewModel? Current { get; private set; }

	/// <summary>Gets a value indicating whether a prompt is shown.</summary>
	public bool IsOpen
	{
		get
		{
			return this.Current != null;
		}
	}

	/// <summary>
	/// Opens the prompt that does what an error's fix offers.
	/// </summary>
	/// <param name="fix">The fix.</param>
	[RelayCommand]
	private void Open(ErrorFix? fix)
	{
		if (fix == null)
		{
			return;
		}

		this.Current = fix.Kind == ErrorFixKind.SignIn
			? new SignInPromptViewModel(fix.PrintSystemName, this.changes, this.passwords, this.Close)
			: new TrustCertificatePromptViewModel(fix, this.cupsTrust, this.changes, this.Close);
	}

	/// <summary>
	/// Opens the prompt that adds a network printer by its URI.
	/// </summary>
	[RelayCommand]
	private void AddPrinter()
	{
		this.Current = new AddPrinterPromptViewModel(this.changes, this.Close);
	}

	/// <summary>
	/// Closes the prompt shown.
	/// </summary>
	private void Close()
	{
		this.Current = null;
	}
}
