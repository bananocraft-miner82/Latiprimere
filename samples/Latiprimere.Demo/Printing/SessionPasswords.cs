namespace Latiprimere.Demo.Printing;

/// <summary>
/// The passwords given this session, in memory only.
/// </summary>
internal sealed class SessionPasswords : ISessionPasswords
{
	private readonly Lock gate = new Lock();                         // Guards the passwords
	private readonly Dictionary<PasswordKey, string> passwords = []; // The passwords, by what they are for

	/// <inheritdoc/>
	public string? Get(PasswordKey key)
	{
		ArgumentNullException.ThrowIfNull(key);

		lock (this.gate)
		{
			return this.passwords.GetValueOrDefault(key);
		}
	}

	/// <inheritdoc/>
	public void Set(PasswordKey key, string? password)
	{
		ArgumentNullException.ThrowIfNull(key);

		lock (this.gate)
		{
			if (string.IsNullOrEmpty(password))
			{
				this.passwords.Remove(key);
			}
			else
			{
				this.passwords[key] = password;
			}
		}
	}
}
