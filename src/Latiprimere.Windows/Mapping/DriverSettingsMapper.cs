using System.Runtime.InteropServices;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Spooler;

namespace Latiprimere.Windows.Mapping;

/// <summary>
/// Gives a job's options what the user chose in the driver's settings window (ADR 0096).
/// </summary>
internal static class DriverSettingsMapper
{
	/// <summary>
	/// Adds the driver's settings to a job's options.
	/// </summary>
	/// <param name="options">The options the window started from.</param>
	/// <param name="settings">The DEVMODEs before and after.</param>
	/// <param name="record">What the driver lists.</param>
	/// <returns>The options to print with.</returns>
	/// <remarks>
	/// A job's typed options are applied over its DEVMODE, so one the user changed in the window has to change too, or it
	/// would undo what they chose. Where the new value has no name here, the typed option is left out, and the DEVMODE
	/// decides. One they didn't change stays as it was, so a job that follows the printer's defaults, or its document's
	/// orientation, still does.
	/// <para>
	/// What has a typed option is taken out of the DEVMODE again, so leaving that option out later, as "Printer's default"
	/// does, gives the printer's default rather than what was chosen in the window.
	/// </para>
	/// </remarks>
	internal static PrintOptions AddTo(PrintOptions options, DriverSettings settings, WindowsCapabilitiesRecord record)
	{
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(record);

		// Pressing OK without a change needn't tie the job to the driver
		if (settings.Before.AsSpan().SequenceEqual(settings.After))
		{
			return options;
		}

		DevMode before = DriverSettingsMapper.ReadPublicPart(settings.Before);
		DevMode after = DriverSettingsMapper.ReadPublicPart(settings.After);

		// The DEVMODE holds what a Print Ticket and features set, and merging them again could undo a change
		Dictionary<string, string> vendorOptions = options.VendorOptions
			.Where(option => !option.Key.StartsWith(WindowsVendorOptions.Prefix, StringComparison.Ordinal))
			.ToDictionary(StringComparer.Ordinal);

		PrintOptions typed = DriverSettingsMapper.AddTypedOptions(options, before, after, record);
		byte[] kept = DriverSettingsMapper.TakeOutTypedSettings(settings, before, after, typed, record);
		vendorOptions[WindowsVendorOptions.DevModeKey] = Convert.ToBase64String(kept);

		return typed with { VendorOptions = vendorOptions };
	}

	/// <summary>
	/// Changes the typed options for what the user changed in the window.
	/// </summary>
	/// <param name="options">The options the window started from.</param>
	/// <param name="before">The settings before.</param>
	/// <param name="after">The settings after.</param>
	/// <param name="record">What the driver lists.</param>
	/// <returns>The options.</returns>
	private static PrintOptions AddTypedOptions(PrintOptions options, DevMode before, DevMode after, WindowsCapabilitiesRecord record)
	{
		PrintOptions result = options;

		if (after.Copies != before.Copies)
		{
			result = result with { Copies = Math.Max((int)after.Copies, PrintOptions.MinimumCopies) };
		}

		if (after.PaperSize != before.PaperSize || after.PaperWidth != before.PaperWidth || after.PaperLength != before.PaperLength)
		{
			result = result with { MediaSize = WindowsCapabilitiesMapper.FindMediaSize(record, after) };
		}

		if (after.Color != before.Color)
		{
			result = result with { ColorMode = WindowsCapabilitiesMapper.ToColorMode(after.Color) ?? ColorMode.PrinterDefault };
		}

		// The driver keeps quality and resolution in one setting
		if (after.PrintQuality != before.PrintQuality || after.YResolution != before.YResolution)
		{
			result = result with
			{
				Quality    = DriverSettingsMapper.ToQuality(after.PrintQuality),
				Resolution = DriverSettingsMapper.ToResolution(after, record)
			};
		}

		if (after.DefaultSource != before.DefaultSource)
		{
			result = result with { InputTray = DriverSettingsMapper.FindTray(record, after.DefaultSource) };
		}

		if (after.MediaType != before.MediaType)
		{
			result = result with { MediaType = DriverSettingsMapper.FindMediaType(record, after.MediaType) };
		}

		// A booklet sets these itself (ADR 0084)
		if (options.Booklet)
		{
			return result;
		}

		if (after.Orientation != before.Orientation)
		{
			result = result with
			{
				Orientation = after.Orientation == DevModeConstants.OrientationLandscape ? PageOrientation.Landscape : PageOrientation.Portrait
			};
		}

		if (after.Duplex != before.Duplex)
		{
			result = result with { Duplex = WindowsCapabilitiesMapper.ToDuplexMode(after.Duplex) ?? DuplexMode.PrinterDefault };
		}

		// Several copies are collated unless the options say not, so the window's word on it is needed for those too
		if (after.Collate != before.Collate || (after.Copies != before.Copies && after.Copies > PrintOptions.MinimumCopies))
		{
			result = result with { Collate = after.Collate != DevModeConstants.CollateFalse };
		}

		return result;
	}

	/// <summary>
	/// Puts each setting that has a typed option back in the DEVMODE to what it was without one. What the user chose
	/// and Latiprimere has no name for stays, as do the driver's own settings.
	/// </summary>
	/// <param name="settings">The DEVMODEs.</param>
	/// <param name="before">The settings before.</param>
	/// <param name="after">The settings after.</param>
	/// <param name="typed">The typed options, with what the user changed.</param>
	/// <param name="record">What the driver lists.</param>
	/// <returns>The DEVMODE to keep.</returns>
	/// <remarks>
	/// Copies, collating several of them, and orientation need nothing: a job always sets those itself.
	/// </remarks>
	private static byte[] TakeOutTypedSettings
	(
		DriverSettings            settings,
		DevMode                   before,
		DevMode                   after,
		PrintOptions              typed,
		WindowsCapabilitiesRecord record
	)
	{
		DevMode start = DriverSettingsMapper.ReadPublicPart(settings.Start);
		DevMode kept = after;

		bool isPaperKept = after.PaperSize == before.PaperSize && after.PaperWidth == before.PaperWidth && after.PaperLength == before.PaperLength;

		// A paper listed twice in one size is told apart only here
		if ((typed.MediaSize is not null || isPaperKept) && !DriverSettingsMapper.IsSecondOfItsSize(record, after, typed.MediaSize))
		{
			DriverSettingsMapper.CopyPaper(ref kept, start);
		}

		if (typed.ColorMode != ColorMode.PrinterDefault || after.Color == before.Color)
		{
			kept.Color = start.Color;
			DriverSettingsMapper.CopyFields(ref kept, start, DevModeConstants.FieldColor);
		}

		if (typed.Duplex != DuplexMode.PrinterDefault || typed.Booklet || after.Duplex == before.Duplex)
		{
			kept.Duplex = start.Duplex;
			DriverSettingsMapper.CopyFields(ref kept, start, DevModeConstants.FieldDuplex);
		}

		bool isQualityKept = after.PrintQuality == before.PrintQuality && after.YResolution == before.YResolution;

		if (typed.Quality != PrintQuality.PrinterDefault || typed.Resolution is not null || isQualityKept)
		{
			kept.PrintQuality = start.PrintQuality;
			kept.YResolution = start.YResolution;
			DriverSettingsMapper.CopyFields(ref kept, start, DevModeConstants.FieldPrintQuality | DevModeConstants.FieldYResolution);
		}

		if (typed.InputTray is not null || after.DefaultSource == before.DefaultSource)
		{
			kept.DefaultSource = start.DefaultSource;
			DriverSettingsMapper.CopyFields(ref kept, start, DevModeConstants.FieldDefaultSource);
		}

		if (typed.MediaType is not null || after.MediaType == before.MediaType)
		{
			kept.MediaType = start.MediaType;
			DriverSettingsMapper.CopyFields(ref kept, start, DevModeConstants.FieldMediaType);
		}

		return DriverSettingsMapper.WithPublicPart(settings.After, kept);
	}

	/// <summary>
	/// Says whether the driver lists the paper chosen after another of the same size, such as A4 without margins after A4.
	/// </summary>
	/// <param name="record">What the driver lists.</param>
	/// <param name="devMode">The DEVMODE.</param>
	/// <param name="size">The size, or <see langword="null"/> when it has no typed option.</param>
	/// <returns>Whether it does, so the size alone would choose the other one.</returns>
	private static bool IsSecondOfItsSize(WindowsCapabilitiesRecord record, DevMode devMode, MediaSize? size)
	{
		return size is not null
			&& WindowsCapabilitiesMapper.FindPaperId(record, size.Name) != devMode.PaperSize
			&& WindowsCapabilitiesMapper.FindPaperId(record, size.Name, devMode.PaperSize) == devMode.PaperSize;
	}

	/// <summary>
	/// Copies the paper, and the ways a DEVMODE can name it.
	/// </summary>
	/// <param name="target">The DEVMODE to change.</param>
	/// <param name="source">The DEVMODE to copy from.</param>
	private static unsafe void CopyPaper(ref DevMode target, DevMode source)
	{
		target.PaperSize = source.PaperSize;
		target.PaperWidth = source.PaperWidth;
		target.PaperLength = source.PaperLength;

		fixed (char* name = target.FormName)
		{
			new ReadOnlySpan<char>(source.FormName, DevModeConstants.FormNameLength).CopyTo(new Span<char>(name, DevModeConstants.FormNameLength));
		}

		DriverSettingsMapper.CopyFields(ref target, source, DevModeConstants.PaperFields);
	}

	/// <summary>
	/// Copies whether some members are set.
	/// </summary>
	/// <param name="target">The DEVMODE to change.</param>
	/// <param name="source">The DEVMODE to copy from.</param>
	/// <param name="fields">The members' DM_* flags.</param>
	private static void CopyFields(ref DevMode target, DevMode source, uint fields)
	{
		target.Fields = (target.Fields & ~fields) | (source.Fields & fields);
	}

	/// <summary>
	/// Gives a copy of a DEVMODE with another public part, and the same private data.
	/// </summary>
	/// <param name="devMode">The DEVMODE.</param>
	/// <param name="part">The public part.</param>
	/// <returns>The copy.</returns>
	private static byte[] WithPublicPart(byte[] devMode, DevMode part)
	{
		byte[] result = [.. devMode];
		ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(new ReadOnlySpan<DevMode>(in part));
		bytes[..Math.Min(Math.Min(bytes.Length, part.Size), result.Length)].CopyTo(result);

		return result;
	}

	/// <summary>
	/// Reads the part of a DEVMODE every driver has. An older driver's is shorter, and the rest is then zero.
	/// </summary>
	/// <param name="devMode">The DEVMODE.</param>
	/// <returns>The part.</returns>
	private static DevMode ReadPublicPart(byte[] devMode)
	{
		DevMode result = default;
		Span<byte> bytes = MemoryMarshal.AsBytes(new Span<DevMode>(ref result));
		int size = Math.Min(bytes.Length, BitConverter.ToUInt16(devMode, (int)Marshal.OffsetOf<DevMode>(nameof(DevMode.Size))));
		devMode.AsSpan(0, Math.Min(size, devMode.Length)).CopyTo(bytes);

		return result;
	}

	/// <summary>
	/// Finds the tray chosen among those the driver lists.
	/// </summary>
	/// <param name="record">What the driver lists.</param>
	/// <param name="binId">Its DMBIN_* number.</param>
	/// <returns>The tray, or <see langword="null"/> if it isn't listed.</returns>
	private static InputTray? FindTray(WindowsCapabilitiesRecord record, short binId)
	{
		return WindowsCapabilitiesMapper.ToInputTrays(record).Find(tray => WindowsCapabilitiesMapper.FindBinId(record, tray.Id) == binId);
	}

	/// <summary>
	/// Finds the paper type chosen among those the driver lists.
	/// </summary>
	/// <param name="record">What the driver lists.</param>
	/// <param name="typeId">Its DMMEDIA_* number.</param>
	/// <returns>The type, or <see langword="null"/> if it isn't listed.</returns>
	private static MediaType? FindMediaType(WindowsCapabilitiesRecord record, uint typeId)
	{
		return WindowsCapabilitiesMapper.ToMediaTypes(record)
			.Find(type => WindowsCapabilitiesMapper.FindMediaTypeId(record, type.Id) == typeId);
	}

	/// <summary>
	/// Maps a DMRES_* value to a quality.
	/// </summary>
	/// <param name="quality">The value, or a resolution.</param>
	/// <returns>The quality, or the printer's default for a resolution.</returns>
	private static PrintQuality ToQuality(short quality)
	{
		return quality switch
		{
			DevModeConstants.QualityDraft                                 => PrintQuality.Draft,
			DevModeConstants.QualityLow or DevModeConstants.QualityMedium => PrintQuality.Normal,
			DevModeConstants.QualityHigh                                  => PrintQuality.High,
			_                                                             => PrintQuality.PrinterDefault
		};
	}

	/// <summary>
	/// Finds the resolution chosen among those the driver lists.
	/// </summary>
	/// <param name="devMode">The DEVMODE.</param>
	/// <param name="record">What the driver lists.</param>
	/// <returns>The resolution, or <see langword="null"/> if a quality was chosen, or it isn't listed.</returns>
	private static PrintResolution? ToResolution(DevMode devMode, WindowsCapabilitiesRecord record)
	{
		short down = devMode.YResolution > 0 ? devMode.YResolution : devMode.PrintQuality;

		return WindowsCapabilitiesMapper.ToResolutions(record)
			.Where(resolution => resolution.Across == devMode.PrintQuality && resolution.Down == down)
			.Cast<PrintResolution?>()
			.FirstOrDefault();
	}
}
