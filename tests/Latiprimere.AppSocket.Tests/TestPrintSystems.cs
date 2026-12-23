using Latiprimere.Testing.Fakes;
using Microsoft.Extensions.Logging;

namespace Latiprimere.AppSocket.Tests;

/// <summary>
/// Creates AppSocket print systems for the scripted socket printers, with short waits so tests run quickly.
/// </summary>
internal static class TestPrintSystems
{
	/// <summary>
	/// Creates a print system with the scripted printers configured, named "Printer 1", "Printer 2" and so on.
	/// </summary>
	/// <param name="configure">Changes to the options, or <see langword="null"/>.</param>
	/// <param name="printers">The scripted printers.</param>
	/// <returns>The print system.</returns>
	public static IPrintSystem Create(Action<AppSocketOptions>? configure, params FakeSocketPrinter[] printers)
	{
		return TestPrintSystems.Create(configure, loggerFactory: null, printers);
	}

	/// <summary>
	/// Creates a print system with the scripted printers configured, logging to a logger factory, such as a
	/// <see cref="RecordingLoggerFactory"/> a test waits on.
	/// </summary>
	/// <param name="configure">Changes to the options, or <see langword="null"/>.</param>
	/// <param name="loggerFactory">Where it logs, or <see langword="null"/> for nowhere.</param>
	/// <param name="printers">The scripted printers.</param>
	/// <returns>The print system.</returns>
	public static IPrintSystem Create(Action<AppSocketOptions>? configure, ILoggerFactory? loggerFactory, params FakeSocketPrinter[] printers)
	{
		AppSocketOptions options = new AppSocketOptions
		{
			ConnectTimeout    = TimeSpan.FromSeconds(5),
			BusyRetryDuration = TimeSpan.Zero,
			CloseTimeout      = TimeSpan.FromSeconds(5)
		};

		for (int index = 0; index < printers.Length; index++)
		{
			options.Printers.Add(new AppSocketPrinterSettings { Address = printers[index].Address, Name = $"Printer {index + 1}" });
		}

		configure?.Invoke(options);

		return AppSocketPrintSystemFactory.Create(options, loggerFactory);
	}

	/// <summary>
	/// Looks up a scripted printer in a print system.
	/// </summary>
	/// <param name="printSystem">The print system.</param>
	/// <param name="printer">The scripted printer.</param>
	/// <returns>The print system's printer.</returns>
	public static async Task<IPrinter> GetPrinterAsync(IPrintSystem printSystem, FakeSocketPrinter printer)
	{
		return await printSystem.FindPrinterAsync(printer.PrinterId) ?? throw new InvalidOperationException($"{printer.PrinterId} wasn't found.");
	}

	/// <summary>
	/// Makes raw content from bytes.
	/// </summary>
	/// <param name="data">The bytes.</param>
	/// <returns>The content.</returns>
	public static PrintContent Raw(byte[] data)
	{
		return PrintContent.FromRaw(new MemoryStream(data));
	}

	/// <summary>
	/// Makes bytes that differ along their length, so a part sent twice or out of order shows.
	/// </summary>
	/// <param name="length">How many.</param>
	/// <param name="seed">What the pattern starts from.</param>
	/// <returns>The bytes.</returns>
	public static byte[] Pattern(int length, int seed = 0)
	{
		byte[] data = new byte[length];

		for (int index = 0; index < length; index++)
		{
			data[index] = (byte)((index * 31) + (index / 251) + seed);
		}

		return data;
	}
}
