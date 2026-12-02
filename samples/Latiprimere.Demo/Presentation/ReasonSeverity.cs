namespace Latiprimere.Demo.Presentation;

/// <summary>
/// How serious a printer's state reason is, from the suffix IPP gives its keyword.
/// </summary>
internal enum ReasonSeverity
{
	/// <summary>No suffix, such as <c>paused</c>: why the printer is as it is.</summary>
	Information = 0,

	/// <summary><c>-report</c>: for information.</summary>
	Report = 1,

	/// <summary><c>-warning</c>: needs attention soon.</summary>
	Warning = 2,

	/// <summary><c>-error</c>: stops printing.</summary>
	Error = 3,
}
