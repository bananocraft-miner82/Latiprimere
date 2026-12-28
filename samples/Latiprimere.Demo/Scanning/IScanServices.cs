using Latiprimere.Demo.Settings;
using Latiprimere.Scanning;

namespace Latiprimere.Demo.Scanning;

/// <summary>
/// Latiprimere's scanning as the demo has it set up, in a container of its own (ADR 0091).
/// </summary>
internal interface IScanServices
{
	/// <summary>
	/// Gets the scanner catalog for the settings: the one built last if they haven't changed since.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <returns>The catalog. The one before it can't be used any more.</returns>
	/// <exception cref="ArgumentException">An address isn't one, or the library refused the settings. The catalog built
	/// last can still be used.</exception>
	IScannerCatalog GetCatalog(ScanningSettings settings);
}
