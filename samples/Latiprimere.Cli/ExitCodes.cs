namespace Latiprimere.Cli;

/// <summary>
/// The process exit codes returned by the CLI.
/// </summary>
internal static class ExitCodes
{
	/// <summary>The command succeeded.</summary>
	internal const int Success = 0;

	/// <summary>A print operation or a scan failed.</summary>
	internal const int PrintFailed = 1;

	/// <summary>No print system, or no scan system, is available.</summary>
	internal const int PrintingUnavailable = 2;

	/// <summary>
	/// <c>hold</c>, <c>release</c>, <c>restart</c> or <c>priority</c> found the job, but its state left nothing to
	/// change, such as releasing a job that isn't held (ADR 0077).
	/// </summary>
	internal const int NotChanged = 3;

	/// <summary>The command line was not understood.</summary>
	internal const int InvalidArguments = 64;
}
