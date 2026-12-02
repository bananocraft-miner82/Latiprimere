using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.ViewModels.Prompts;

/// <summary>
/// Asks for a user name and password after a print system refused one, and gives them to the print system as its
/// credentials: the user name is saved, the password kept only until the demo closes (ADR 0068, "DA-5 in detail",
/// decision 2). The print systems are then built again; a job that failed isn't sent again.
/// </summary>
internal sealed partial class SignInPromptViewModel : PromptViewModel
{
	private readonly SettingsChanges changes;    // Saves the user name and builds the print systems again
	private readonly ISessionPasswords passwords; // Where the password is kept

	/// <summary>
	/// Initialises a new instance of the <see cref="SignInPromptViewModel"/> class.
	/// </summary>
	/// <param name="printSystemName">The print system that asked, such as "IPP", or null if not known.</param>
	/// <param name="changes">Saves the user name and builds the print systems again.</param>
	/// <param name="passwords">Where the password is kept.</param>
	/// <param name="close">Closes the prompt.</param>
	public SignInPromptViewModel(string? printSystemName, SettingsChanges changes, ISessionPasswords passwords, Action close)
		: base(DemoStrings.SignInPromptTitle, DemoStrings.SignInConfirm, close)
	{
		ArgumentNullException.ThrowIfNull(changes);
		ArgumentNullException.ThrowIfNull(passwords);

		this.changes = changes;
		this.passwords = passwords;

		// The print system that asked, else a choice, network printers first
		PrintSystemChoice? known = PrintSystemChoice.For(printSystemName);

		this.CanChooseTarget = known == null;
		this.Target = known ?? PrintSystemChoice.All[0];
	}

	/// <summary>Gets a value indicating whether the user chooses where the password goes, as the print system isn't known.</summary>
	public bool CanChooseTarget { get; }

	/// <summary>Gets or sets where the password goes.</summary>
	[ObservableProperty]
	public partial PrintSystemChoice Target { get; set; }

	/// <summary>Gets or sets the user name.</summary>
	[ObservableProperty]
	public partial string UserName { get; set; } = string.Empty;

	/// <summary>Gets or sets the password.</summary>
	[ObservableProperty]
	public partial string Password { get; set; } = string.Empty;

	/// <inheritdoc/>
	protected override async Task<string?> ConfirmCoreAsync(CancellationToken cancellationToken)
	{
		if (string.IsNullOrWhiteSpace(this.UserName))
		{
			return DemoStrings.UserNameMissing;
		}

		if (string.IsNullOrEmpty(this.Password))
		{
			return DemoStrings.PasswordMissing;
		}

		PasswordKey key = new PasswordKey(this.Target.Scope);
		string? previous = this.passwords.Get(key);
		string userName = this.UserName.Trim();
		DemoSettings current = this.changes.Current;

		DemoSettings next = this.Target.Scope switch
		{
			PrintSystemScope.CupsServer => current with { Cups = current.Cups with { SignInUserName = userName } },
			PrintSystemScope.WindowsIpp => current with { Windows = current.Windows with { IppSignInUserName = userName } },
			_ => current with { Ipp = current.Ipp with { SignInUserName = userName } },
		};

		// The password first, so the print systems built again have it; put back if the settings are refused
		this.passwords.Set(key, this.Password);

		OptionsCheck check = await this.changes.ApplyAsync(next, cancellationToken);

		if (check.HasErrors)
		{
			this.passwords.Set(key, previous);
		}

		return PromptViewModel.FirstError(check);
	}

	/// <summary>
	/// Fills in the user name saved for where the password goes.
	/// </summary>
	/// <param name="value">Where it goes.</param>
	partial void OnTargetChanged(PrintSystemChoice value)
	{
		DemoSettings current = this.changes.Current;

		this.UserName = value.Scope switch
		{
			PrintSystemScope.CupsServer => current.Cups.SignInUserName,
			PrintSystemScope.WindowsIpp => current.Windows.IppSignInUserName,
			_ => current.Ipp.SignInUserName,
		} ?? string.Empty;
	}
}
