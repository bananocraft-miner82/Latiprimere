using Latiprimere.AppSocket.Resources;
using Microsoft.Extensions.Logging;

namespace Latiprimere.AppSocket;

/// <summary>
/// Creates the AppSocket print system, for applications that don't use dependency injection.
/// </summary>
public static class AppSocketPrintSystemFactory
{
	/// <summary>
	/// Creates a print system that sends raw data to printers on port 9100, or another raw port.
	/// </summary>
	/// <param name="options">The printers and settings, or <see langword="null"/> for none: then the print system
	/// lists no printers, and finds one only with <see cref="AppSocketOptions.AllowAnyPrinterAddress"/>.</param>
	/// <param name="loggerFactory">
	/// The application's logger factory, or <see langword="null"/> to log nothing. The print system logs under the
	/// category <c>Latiprimere.AppSocket</c>.
	/// </param>
	/// <returns>
	/// The print system. Dispose it, for example with <c>using</c>, when it is no longer needed; jobs still being sent
	/// are then stopped.
	/// </returns>
	/// <exception cref="ArgumentException">A printer has no settings or no address, an address isn't a
	/// <c>socket://host[:port]</c> URI, two printers have the same address, or
	/// <see cref="AppSocketOptions.DefaultPrinterAddress"/> isn't one of them.</exception>
	public static IPrintSystem Create(AppSocketOptions? options = null, ILoggerFactory? loggerFactory = null)
	{
		options ??= new AppSocketOptions();

		IReadOnlyList<(AppSocketAddress Address, AppSocketPrinterSettings Settings)> printers = AppSocketPrintSystemFactory.ReadPrinters(options);
		AppSocketAddress? defaultAddress = AppSocketPrintSystemFactory.ReadDefaultAddress(options, printers);
		AppSocketContext context = AppSocketContext.Create(options, AppSocketLog.CreateLogger(loggerFactory));

		return new AppSocketPrintSystem(context, printers, defaultAddress, options.AllowAnyPrinterAddress);
	}

	/// <summary>
	/// Checks the options, so a mistake is reported where it was made rather than when the catalog is first used.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <exception cref="ArgumentException">They aren't valid, as for <see cref="Create"/>.</exception>
	internal static void ValidateOptions(AppSocketOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		IReadOnlyList<(AppSocketAddress Address, AppSocketPrinterSettings Settings)> printers = AppSocketPrintSystemFactory.ReadPrinters(options);
		AppSocketPrintSystemFactory.ReadDefaultAddress(options, printers);
	}

	/// <summary>
	/// Reads and checks the configured printers' addresses.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <returns>The printers, with their addresses, in order.</returns>
	/// <exception cref="ArgumentException">A printer has no settings or address, an address isn't valid, or two are
	/// the same.</exception>
	private static List<(AppSocketAddress Address, AppSocketPrinterSettings Settings)> ReadPrinters(AppSocketOptions options)
	{
		List<(AppSocketAddress Address, AppSocketPrinterSettings Settings)> printers = new List<(AppSocketAddress, AppSocketPrinterSettings)>();
		HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);

		foreach (AppSocketPrinterSettings? settings in options.Printers)
		{
			if (settings?.Address is null)
			{
				throw new ArgumentException(ExceptionMessages.PrinterAddressMissing, nameof(options));
			}

			if (!AppSocketAddress.TryParse(settings.Address, out AppSocketAddress? address))
			{
				throw AppSocketPrintSystemFactory.InvalidAddress(settings.Address, nameof(options));
			}

			if (!ids.Add(address.Id))
			{
				throw new ArgumentException(ExceptionMessages.FormatDuplicatePrinterAddress(address.Id), nameof(options));
			}

			printers.Add((address, settings));
		}

		return printers;
	}

	/// <summary>
	/// Reads and checks the default printer's address.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="printers">The configured printers.</param>
	/// <returns>The default printer's address, or <see langword="null"/> if none is set.</returns>
	/// <exception cref="ArgumentException">The address isn't valid, or isn't one of the printers.</exception>
	private static AppSocketAddress? ReadDefaultAddress
	(
		AppSocketOptions                                                       options,
		IReadOnlyList<(AppSocketAddress Address, AppSocketPrinterSettings Settings)> printers
	)
	{
		if (options.DefaultPrinterAddress is null)
		{
			return null;
		}

		if (!AppSocketAddress.TryParse(options.DefaultPrinterAddress, out AppSocketAddress? address))
		{
			throw AppSocketPrintSystemFactory.InvalidAddress(options.DefaultPrinterAddress, nameof(options));
		}

		if (!printers.Any(printer => printer.Address.Id == address.Id))
		{
			throw new ArgumentException(ExceptionMessages.FormatDefaultPrinterNotConfigured(options.DefaultPrinterAddress.OriginalString), nameof(options));
		}

		return address;
	}

	/// <summary>
	/// Creates the exception for an address that isn't an AppSocket printer's, without the user name and password it
	/// may have in it, as messages are often logged.
	/// </summary>
	/// <param name="address">The address as given.</param>
	/// <param name="parameterName">The name of the parameter it came from.</param>
	/// <returns>The exception, ready to throw.</returns>
	private static ArgumentException InvalidAddress(Uri address, string parameterName)
	{
		string message = address.IsAbsoluteUri && address.UserInfo.Length > 0
			? ExceptionMessages.FormatPrinterAddressHasUserInfo(address.GetComponents(UriComponents.AbsoluteUri & ~UriComponents.UserInfo, UriFormat.UriEscaped))
			: ExceptionMessages.FormatInvalidPrinterAddress(address.OriginalString);

		return new ArgumentException(message, parameterName);
	}
}
