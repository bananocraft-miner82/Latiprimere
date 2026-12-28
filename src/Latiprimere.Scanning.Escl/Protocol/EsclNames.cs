namespace Latiprimere.Scanning.Escl.Protocol;

/// <summary>
/// The names eSCL gives colours, formats and states, and what they are here (docs/scanning-sources.md).
/// </summary>
internal static class EsclNames
{
	/// <summary>
	/// Reads a colour mode.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <returns>The mode, or <see langword="null"/> for one not known, such as 16 bits a colour.</returns>
	internal static ScanColorMode? ToColorMode(string name)
	{
		return name switch
		{
			"BlackAndWhite1" => ScanColorMode.BlackAndWhite,
			"Grayscale8"     => ScanColorMode.Grayscale,
			"RGB24"          => ScanColorMode.Color,
			_                => null
		};
	}

	/// <summary>
	/// Names a colour mode.
	/// </summary>
	/// <param name="mode">The mode, not <see cref="ScanColorMode.Automatic"/>.</param>
	/// <returns>Its name.</returns>
	internal static string FromColorMode(ScanColorMode mode)
	{
		return mode switch
		{
			ScanColorMode.BlackAndWhite => "BlackAndWhite1",
			ScanColorMode.Grayscale     => "Grayscale8",
			ScanColorMode.Color         => "RGB24",
			_                           => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
		};
	}

	/// <summary>
	/// Reads a format.
	/// </summary>
	/// <param name="name">Its MIME type.</param>
	/// <returns>The format, or <see langword="null"/> for one not known, such as a scanner's own.</returns>
	internal static ScanFormat? ToFormat(string name)
	{
		return name.ToLowerInvariant() switch
		{
			"image/jpeg"      => ScanFormat.Jpeg,
			"application/pdf" => ScanFormat.Pdf,
			_                 => null
		};
	}

	/// <summary>
	/// Names a format.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <returns>Its MIME type.</returns>
	internal static string FromFormat(ScanFormat format)
	{
		return format switch
		{
			ScanFormat.Jpeg => "image/jpeg",
			ScanFormat.Pdf  => "application/pdf",
			_               => throw new ArgumentOutOfRangeException(nameof(format), format, null)
		};
	}

	/// <summary>
	/// Reads the scanner's state.
	/// </summary>
	/// <param name="name">Its name, or <see langword="null"/>.</param>
	/// <returns>The state.</returns>
	internal static ScannerState ToScannerState(string? name)
	{
		return name switch
		{
			"Idle"       => ScannerState.Idle,
			"Processing" => ScannerState.Processing,
			"Stopped"    => ScannerState.Stopped,
			_            => ScannerState.Unknown
		};
	}

	/// <summary>
	/// Reads the feeder's state.
	/// </summary>
	/// <param name="name">Its name, or <see langword="null"/>.</param>
	/// <returns>The state.</returns>
	internal static ScanFeederState ToFeederState(string? name)
	{
		return name switch
		{
			"ScannerAdfEmpty"      => ScanFeederState.Empty,
			"ScannerAdfLoaded"     => ScanFeederState.Loaded,
			"ScannerAdfProcessing" => ScanFeederState.Processing,

			// A Canon TS7500i also gives it after an empty feeder
			"ScannerAdfJam"        => ScanFeederState.Jammed,
			_                      => ScanFeederState.Unknown
		};
	}
}
