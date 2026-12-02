using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// Signing in to a print system: a user name, saved, and a password for this session only, for every printer; and,
/// for network printers, a user name and password for particular printers, by URI (ADR 0068, "DA-5 in detail",
/// decision 2).
/// </summary>
internal sealed partial class SignInViewModel : EditableViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="SignInViewModel"/> class.
	/// </summary>
	/// <param name="scope">Whose passwords they are.</param>
	/// <param name="userNameField">The user name's field, as the settings' checks name it.</param>
	/// <param name="printerSignInsField">The particular printers' field, or null when the print system has none.</param>
	/// <param name="edited">Tells the page it was edited.</param>
	public SignInViewModel(PrintSystemScope scope, string userNameField, string? printerSignInsField, Action edited)
		: base(edited)
	{
		this.Scope = scope;
		this.UserName = new TextSettingViewModel(userNameField, edited);
		this.PrinterSignIns = printerSignInsField == null ? null : new RowListViewModel(printerSignInsField, edited);
	}

	/// <summary>Gets whose passwords they are.</summary>
	public PrintSystemScope Scope { get; }

	/// <summary>Gets the user name for every printer.</summary>
	public TextSettingViewModel UserName { get; }

	/// <summary>Gets or sets a new password for this session; empty to keep the one given.</summary>
	[ObservableProperty]
	public partial string Password { get; set; } = string.Empty;

	/// <summary>Gets or sets a value indicating whether a password was given this session.</summary>
	[ObservableProperty]
	public partial bool PasswordGiven { get; set; }

	/// <summary>Gets particular printers' user names and passwords, by URI, or null when the print system has none.</summary>
	public RowListViewModel? PrinterSignIns { get; }

	/// <summary>
	/// Shows saved user names.
	/// </summary>
	/// <param name="userName">The user name for every printer, or null.</param>
	/// <param name="printerSignIns">Particular printers' user names.</param>
	public void Load(string? userName, IReadOnlyList<PrinterSignIn> printerSignIns)
	{
		ArgumentNullException.ThrowIfNull(printerSignIns);

		this.UserName.Load(userName);
		this.PrinterSignIns?.Load(printerSignIns.Select(signIn => (signIn.PrinterUri, signIn.UserName)));
	}

	/// <summary>
	/// Reads particular printers' user names.
	/// </summary>
	/// <returns>The user names, by printer.</returns>
	public IReadOnlyList<PrinterSignIn> ReadPrinterSignIns()
	{
		return this.PrinterSignIns == null
			? []
			: [.. this.PrinterSignIns.Rows.Select(row => new PrinterSignIn { PrinterUri = row.First.Trim(), UserName = row.Second.Trim() })];
	}

	/// <summary>
	/// Gives the new passwords typed, each with where it goes.
	/// </summary>
	/// <param name="passwords">Where to add them.</param>
	public void CollectPasswords(ICollection<KeyValuePair<PasswordKey, string>> passwords)
	{
		ArgumentNullException.ThrowIfNull(passwords);

		if (this.Password.Length > 0)
		{
			passwords.Add(new KeyValuePair<PasswordKey, string>(new PasswordKey(this.Scope), this.Password));
		}

		foreach (RowViewModel row in this.PrinterSignIns?.Rows ?? [])
		{
			if (row.Password.Length > 0)
			{
				passwords.Add(new KeyValuePair<PasswordKey, string>(new PasswordKey(this.Scope, row.First.Trim()), row.Password));
			}
		}
	}

	/// <summary>
	/// Says whether a new password was typed.
	/// </summary>
	/// <returns>Whether one was.</returns>
	public bool HasNewPassword()
	{
		return this.Password.Length > 0 || (this.PrinterSignIns?.Rows.Any(row => row.Password.Length > 0) ?? false);
	}

	/// <summary>
	/// Empties the passwords typed, and says which were given this session.
	/// </summary>
	/// <param name="passwords">The session's passwords.</param>
	public void ShowPasswords(ISessionPasswords passwords)
	{
		ArgumentNullException.ThrowIfNull(passwords);

		this.Password = string.Empty;
		this.PasswordGiven = passwords.Get(new PasswordKey(this.Scope)) != null;

		foreach (RowViewModel row in this.PrinterSignIns?.Rows ?? [])
		{
			row.Password = string.Empty;
			row.PasswordGiven = passwords.Get(new PasswordKey(this.Scope, row.First.Trim())) != null;
		}
	}

	/// <summary>
	/// Shows what the library refused beside the user names.
	/// </summary>
	/// <param name="errors">What was refused, by field.</param>
	/// <param name="shown">Where to note the fields shown.</param>
	public void ShowErrors(IReadOnlyDictionary<string, string> errors, ISet<string> shown)
	{
		ArgumentNullException.ThrowIfNull(errors);
		ArgumentNullException.ThrowIfNull(shown);

		this.UserName.Error = errors.GetValueOrDefault(this.UserName.Field);
		shown.Add(this.UserName.Field);
		this.PrinterSignIns?.ShowErrors(errors, shown);
	}

	/// <inheritdoc/>
	protected override bool IsEdit(string? propertyName)
	{
		return base.IsEdit(propertyName) && propertyName != nameof(this.PasswordGiven);
	}
}
