namespace Latiprimere.Windows;

/// <summary>
/// Enumerates which setting a Windows printer's driver is sent when a job sets both <see cref="PrintOptions.Quality"/>
/// and <see cref="PrintOptions.Resolution"/> (<see cref="WindowsOptions.QualityWithResolution"/>). A driver keeps
/// them in one setting, so it can be sent only one.
/// </summary>
public enum WindowsQualityWithResolution
{
	/// <summary>
	/// The resolution is sent, and the quality isn't, as the resolution says more. The default.
	/// </summary>
	Resolution = 0,

	/// <summary>
	/// The quality is sent, and the resolution isn't.
	/// </summary>
	Quality = 1,
}
