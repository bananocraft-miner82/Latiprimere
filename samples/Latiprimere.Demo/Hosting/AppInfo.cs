using System.Reflection;
using System.Runtime.InteropServices;

namespace Latiprimere.Demo.Hosting;

/// <summary>
/// What the demo is running on, for the status bar and for bug reports.
/// </summary>
/// <param name="LatiprimereVersion">Latiprimere's version, such as <c>11.0.13-preview</c>.</param>
/// <param name="OperatingSystem">The operating system's name and version.</param>
/// <param name="Architecture">The operating system's processor architecture.</param>
/// <param name="Runtime">The .NET runtime's name and version.</param>
internal sealed record AppInfo(string LatiprimereVersion, string OperatingSystem, string Architecture, string Runtime)
{
	private const char SourceRevisionSeparator = '+'; // Starts the commit hash .NET adds to an informational version

	/// <summary>
	/// Reads what the demo is running on.
	/// </summary>
	/// <returns>The details.</returns>
	public static AppInfo ForCurrentProcess()
	{
		// Latiprimere's version as its package gives it, without the commit it was built from
		Assembly latiprimere = typeof(PrinterCatalog).Assembly;
		string version = latiprimere.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
			?? latiprimere.GetName().Version?.ToString()
			?? string.Empty;

		int separator = version.IndexOf(AppInfo.SourceRevisionSeparator, StringComparison.Ordinal);

		if (separator >= 0)
		{
			version = version[..separator];
		}

		return new AppInfo(
			version,
			RuntimeInformation.OSDescription,
			RuntimeInformation.OSArchitecture.ToString(),
			RuntimeInformation.FrameworkDescription);
	}
}
