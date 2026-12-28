using System.Globalization;
using System.Resources;

namespace Latiprimere;

/// <summary>
/// The messages of HTTP connections to devices, read from <c>HttpMessages.resx</c> beside it, which each library that
/// links this area embeds under the same name (ADR 0085, D5). Written by hand, as the source generator can't name a
/// class for a file outside the project.
/// </summary>
internal static class HttpMessages
{
	/// <summary>The embedded resources.</summary>
	private static readonly ResourceManager Resources = new ResourceManager("Latiprimere.Common.Http.HttpMessages", typeof(HttpMessages).Assembly);

	/// <summary>Formats the message for a request whose body the device stopped reading.</summary>
	/// <param name="seconds">The limit that ran out, in seconds.</param>
	/// <returns>The message.</returns>
	internal static string FormatTransferStalledSending(object? seconds)
	{
		return string.Format(CultureInfo.CurrentCulture, HttpMessages.Get("TransferStalledSending"), seconds);
	}

	/// <summary>Formats the message for a request that wasn't answered once it was sent.</summary>
	/// <param name="seconds">The limit that ran out, in seconds.</param>
	/// <returns>The message.</returns>
	internal static string FormatTransferStalledAwaitingResponse(object? seconds)
	{
		return string.Format(CultureInfo.CurrentCulture, HttpMessages.Get("TransferStalledAwaitingResponse"), seconds);
	}

	/// <summary>Formats the message for a certificate fingerprint that isn't one.</summary>
	/// <param name="fingerprint">The fingerprint given.</param>
	/// <returns>The message.</returns>
	internal static string FormatCertificateFingerprintInvalid(object? fingerprint)
	{
		return string.Format(CultureInfo.CurrentCulture, HttpMessages.Get("CertificateFingerprintInvalid"), fingerprint);
	}

	/// <summary>Reads one message.</summary>
	/// <param name="name">Its name.</param>
	/// <returns>The message.</returns>
	private static string Get(string name)
	{
		return HttpMessages.Resources.GetString(name, CultureInfo.CurrentUICulture) ?? name;
	}
}
