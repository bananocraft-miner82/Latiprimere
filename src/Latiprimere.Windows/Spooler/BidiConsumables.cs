using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Resources;

namespace Latiprimere.Windows.Spooler;

/// <summary>
/// Asks a printer's driver for its consumables through bidirectional communication, <c>GetAll</c> on
/// <c>\Printer.Consumables</c> (ADR 0066). WSD queues answer, as a Canon's did on 2026-12-01; drivers without bidi
/// support refuse the request, and give none.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class BidiConsumables
{
	private const string Prefix = @"\Printer.Consumables."; // Each value's schema starts so, then the name and a property

	/// <summary>
	/// Reads the consumables.
	/// </summary>
	/// <param name="printerName">The printer.</param>
	/// <returns>The consumables, in the order the driver first names them; none when the driver doesn't answer.</returns>
	/// <exception cref="PrintException">COM, or binding to the printer, failed.</exception>
	internal static IReadOnlyList<WindowsConsumableRecord> Read(string printerName)
	{
		ArgumentNullException.ThrowIfNull(printerName);

		// Calls run on thread-pool threads, which may not have joined an apartment yet
		int initialised = PrintTicketNative.CoInitializeEx(IntPtr.Zero, PrintTicketConstants.MultiThreaded);

		if (initialised < 0 && initialised != PrintTicketConstants.ChangedMode)
		{
			throw BidiConsumables.CreateException(printerName, nameof(PrintTicketNative.CoInitializeEx), initialised);
		}

		IntPtr spooler = IntPtr.Zero;
		IntPtr request = IntPtr.Zero;
		bool isBound = false;

		try
		{
			BidiConsumables.ThrowIfFailed(printerName, nameof(BidiNative.CoCreateInstance), BidiNative.CoCreateInstance(BidiNative.BidiSplClass, IntPtr.Zero, BidiNative.InProcessServer, BidiNative.BidiSplInterface, out spooler));
			BidiConsumables.ThrowIfFailed(printerName, nameof(BidiNative.BindDevice), BidiNative.BindDevice(spooler, printerName));
			isBound = true;
			BidiConsumables.ThrowIfFailed(printerName, nameof(BidiNative.CoCreateInstance), BidiNative.CoCreateInstance(BidiNative.BidiRequestClass, IntPtr.Zero, BidiNative.InProcessServer, BidiNative.BidiRequestInterface, out request));
			BidiConsumables.ThrowIfFailed(printerName, nameof(BidiNative.SetSchema), BidiNative.SetSchema(request, BidiNative.ConsumablesSchema));

			// A driver without bidi support refuses the request, or answers it with an error of its own
			if (BidiNative.SendRecv(spooler, BidiNative.GetAll, request) < 0
				|| BidiNative.GetResult(request, out int result) < 0
				|| result < 0
				|| BidiNative.GetEnumCount(request, out uint count) < 0)
			{
				return [];
			}

			return BidiConsumables.ReadValues(request, count);
		}
		finally
		{
			BidiNative.Release(request);

			if (isBound)
			{
				_ = BidiNative.UnbindDevice(spooler);
			}

			BidiNative.Release(spooler);

			if (initialised >= 0)
			{
				PrintTicketNative.CoUninitialize();
			}
		}
	}

	/// <summary>
	/// Collects a request's values into consumables.
	/// </summary>
	/// <param name="request">The IBidiRequest, answered.</param>
	/// <param name="count">How many values it holds.</param>
	/// <returns>The consumables.</returns>
	private static List<WindowsConsumableRecord> ReadValues(IntPtr request, uint count)
	{
		List<string> names = [];
		Dictionary<string, WindowsConsumableRecord> byName = new Dictionary<string, WindowsConsumableRecord>(StringComparer.Ordinal);

		for (uint index = 0; index < count; index++)
		{
			if (BidiNative.GetOutputData(request, index, out IntPtr schemaText, out uint type, out IntPtr data, out uint size) < 0)
			{
				continue;
			}

			try
			{
				string? schema = schemaText == IntPtr.Zero ? null : Marshal.PtrToStringUni(schemaText);

				if (schema is null || !schema.StartsWith(BidiConsumables.Prefix, StringComparison.Ordinal))
				{
					continue;
				}

				int colon = schema.LastIndexOf(':');

				if (colon <= BidiConsumables.Prefix.Length)
				{
					continue;
				}

				string name = schema[BidiConsumables.Prefix.Length..colon];
				string property = schema[(colon + 1)..];

				if (!byName.TryGetValue(name, out WindowsConsumableRecord? consumable))
				{
					consumable = new WindowsConsumableRecord { Name = name };
					names.Add(name);
				}

				byName[name] = BidiConsumables.WithValue(consumable, property, type, data, size);
			}
			finally
			{
				BidiNative.CoTaskMemFree(schemaText);
				BidiNative.CoTaskMemFree(data);
			}
		}

		return names.Select(name => byName[name]).ToList();
	}

	/// <summary>
	/// Sets one property of a consumable from a value.
	/// </summary>
	/// <param name="consumable">The consumable so far.</param>
	/// <param name="property">The property, such as <c>Level</c>.</param>
	/// <param name="type">The value's bidi type.</param>
	/// <param name="data">The value.</param>
	/// <param name="size">Its size in bytes.</param>
	/// <returns>The consumable with it, or as it was for a property or type not read.</returns>
	private static WindowsConsumableRecord WithValue(WindowsConsumableRecord consumable, string property, uint type, IntPtr data, uint size)
	{
		if (data == IntPtr.Zero)
		{
			return consumable;
		}

		bool isText = type is BidiNative.StringType or BidiNative.TextType or BidiNative.EnumType;
		string? text = isText ? Marshal.PtrToStringUni(data, (int)(size / sizeof(char))).TrimEnd('\0') : null;
		int? number = type is BidiNative.IntegerType or BidiNative.BooleanType && size >= sizeof(int) ? Marshal.ReadInt32(data) : null;

		return property switch
		{
			"Level" when number is not null     => consumable with { Level = number },
			"Type" when text is not null        => consumable with { Type = text },
			"Color" when text is not null       => consumable with { Color = text },
			"Installed" when number is not null => consumable with { IsInstalled = number != 0 },
			_                                   => consumable,
		};
	}

	/// <summary>
	/// Throws for a failed HRESULT.
	/// </summary>
	/// <param name="printerName">The printer.</param>
	/// <param name="method">The method that returned it.</param>
	/// <param name="result">The HRESULT.</param>
	private static void ThrowIfFailed(string printerName, string method, int result)
	{
		if (result < 0)
		{
			throw BidiConsumables.CreateException(printerName, method, result);
		}
	}

	/// <summary>
	/// Creates the exception for a failed call.
	/// </summary>
	/// <param name="printerName">The printer.</param>
	/// <param name="method">The method.</param>
	/// <param name="result">Its HRESULT.</param>
	/// <returns>The exception, with the HRESULT as its native error code.</returns>
	private static PrintException CreateException(string printerName, string method, int result)
	{
		string code = result.ToString("X8", CultureInfo.InvariantCulture);

		return new PrintException(ExceptionMessages.FormatBidiCallFailed(printerName, method, code, new Win32Exception(result).Message))
		{
			NativeErrorCode = result
		};
	}
}
