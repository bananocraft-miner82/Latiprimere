namespace Latiprimere.Demo.Printing;

/// <summary>
/// The passwords given this session, held in memory until the demo closes and never saved, logged or shown
/// (ADR 0068, D5). The print systems are given them when they are built.
/// </summary>
internal interface ISessionPasswords
{
	/// <summary>
	/// Gets a password given this session.
	/// </summary>
	/// <param name="key">Which password.</param>
	/// <returns>The password, or null if none was given.</returns>
	string? Get(PasswordKey key);

	/// <summary>
	/// Holds a password for the session, or forgets it.
	/// </summary>
	/// <param name="key">Which password.</param>
	/// <param name="password">The password, or null or empty to forget it.</param>
	void Set(PasswordKey key, string? password);
}
