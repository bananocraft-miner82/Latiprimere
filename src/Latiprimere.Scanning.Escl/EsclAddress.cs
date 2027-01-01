using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// Reads and compares scanners' addresses, such as <c>http://192.168.1.20/eSCL</c>, and those of their scans.
/// </summary>
internal static class EsclAddress
{
	/// <summary>The path scanners nearly always use, for an address without one.</summary>
	internal const string DefaultPath = "eSCL";

	/// <summary>
	/// Tells whether a URI can be a scanner's: absolute, and <c>http</c> or <c>https</c>.
	/// </summary>
	/// <param name="uri">The URI.</param>
	/// <returns>Whether it can.</returns>
	internal static bool IsScannerUri([NotNullWhen(true)] Uri? uri)
	{
		return uri is { IsAbsoluteUri: true, Scheme: "http" or "https" };
	}

	/// <summary>
	/// Puts a scanner's URI in one form: with a path, and without a slash at the end, a query or a user name.
	/// </summary>
	/// <param name="uri">A URI that <see cref="IsScannerUri"/> allows.</param>
	/// <returns>The URI, to which <c>/ScannerStatus</c> and the rest can be added.</returns>
	internal static Uri Normalize(Uri uri)
	{
		string path = uri.AbsolutePath.TrimEnd('/');

		return new Uri(EsclAddress.GetAuthority(uri) + (path.Length == 0 ? "/" + EsclAddress.DefaultPath : path));
	}

	/// <summary>
	/// Makes the address of something at a scanner.
	/// </summary>
	/// <param name="parent">The scanner's or the scan's normalised address.</param>
	/// <param name="name">What, such as <c>ScannerStatus</c>.</param>
	/// <returns>The address.</returns>
	internal static Uri Append(Uri parent, string name)
	{
		return new Uri(parent.AbsoluteUri + "/" + name);
	}

	/// <summary>
	/// Reads the address a scanner gives a new scan. Only its path is used, at the scanner's own scheme, host and port:
	/// a scanner could otherwise send the application's requests, and its password, anywhere.
	/// </summary>
	/// <param name="scannerUri">The scanner's normalised address.</param>
	/// <param name="location">What its <c>Location</c> header says: an address or a path.</param>
	/// <returns>The scan's address, or <see langword="null"/> if it doesn't give one.</returns>
	internal static Uri? TryReadJobUri(Uri scannerUri, string? location)
	{
		if (string.IsNullOrWhiteSpace(location)
			|| !Uri.TryCreate(EsclAddress.Append(scannerUri, "ScanJobs"), location.Trim(), out Uri? resolved)
			|| !EsclAddress.IsScannerUri(resolved))
		{
			return null;
		}

		string path = resolved.AbsolutePath.TrimEnd('/');

		return path.Length == 0 ? null : new Uri(EsclAddress.GetAuthority(scannerUri) + path);
	}

	/// <summary>
	/// Gets a scan's identifier from its address: the last part of its path.
	/// </summary>
	/// <param name="address">The address or path.</param>
	/// <returns>The identifier, such as a number, a UUID or a <c>urn:uuid:</c>.</returns>
	internal static string GetJobId(string address)
	{
		string trimmed = address.Trim().TrimEnd('/');

		return Uri.UnescapeDataString(trimmed[(trimmed.LastIndexOf('/') + 1)..]);
	}

	/// <summary>
	/// Makes a key for a scanner's host and port, in lower case, whatever its scheme and path.
	/// </summary>
	/// <param name="uri">The address.</param>
	/// <returns>The key, such as <c>192.168.1.20:443</c>.</returns>
	internal static string ToHostPort(Uri uri)
	{
		return string.Create(CultureInfo.InvariantCulture, $"{uri.IdnHost.Trim('[', ']').ToLowerInvariant()}:{uri.Port}");
	}

	/// <summary>
	/// Writes a URI without any user name or password it carries, for messages.
	/// </summary>
	/// <param name="uri">The URI.</param>
	/// <returns>Its text.</returns>
	internal static string WithoutUserInfo(Uri uri)
	{
		return uri.IsAbsoluteUri && uri.UserInfo.Length > 0
			? uri.GetComponents(UriComponents.AbsoluteUri & ~UriComponents.UserInfo, UriFormat.UriEscaped)
			: uri.ToString();
	}

	/// <summary>
	/// Gets a URI's scheme, host and port, without a user name.
	/// </summary>
	/// <param name="uri">The URI.</param>
	/// <returns>Them, such as <c>http://192.168.1.20:8080</c>.</returns>
	private static string GetAuthority(Uri uri)
	{
		return uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);
	}
}
