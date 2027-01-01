namespace Latiprimere.Ipp.Connections;

/// <summary>
/// What became of the last access token asked for, for one printer.
/// </summary>
internal enum AccessTokenState
{
	/// <summary>None has been asked for.</summary>
	NotAsked,

	/// <summary>The provider gave one, and it was sent.</summary>
	Given,

	/// <summary>The provider gave none.</summary>
	NotGiven,

	/// <summary>The printer refused the one it was sent.</summary>
	Refused
}
