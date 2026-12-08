using System.Text.RegularExpressions;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// What the library refused of the settings, by field, found by setting them on its own options objects and
/// registering them, so the demo doesn't write the limits a second time (ADR 0068, "DA-5 in detail").
/// </summary>
/// <remarks>
/// A field is named by its <see cref="SettingsField"/>; one row of a list by the list's field and its index, as
/// <see cref="Row"/> gives it.
/// </remarks>
internal sealed partial class OptionsCheck
{
	private readonly Dictionary<string, string> errors = new Dictionary<string, string>(StringComparer.Ordinal); // By field

	/// <summary>Gets what was refused, by field: the first reason for each.</summary>
	public IReadOnlyDictionary<string, string> Errors
	{
		get
		{
			return this.errors;
		}
	}

	/// <summary>Gets a value indicating whether anything was refused.</summary>
	public bool HasErrors
	{
		get
		{
			return this.errors.Count > 0;
		}
	}

	/// <summary>
	/// Names one row of a list.
	/// </summary>
	/// <param name="field">The list's field.</param>
	/// <param name="index">The row.</param>
	/// <returns>The row's name.</returns>
	public static string Row(string field, int index)
	{
		return string.Concat(field, "[", index.ToString(System.Globalization.CultureInfo.InvariantCulture), "]");
	}

	/// <summary>
	/// Sets a value on an options object, recording the library's reason if it refuses it.
	/// </summary>
	/// <param name="field">The field the value comes from.</param>
	/// <param name="set">Sets it.</param>
	public void Set(string field, Action set)
	{
		ArgumentNullException.ThrowIfNull(set);

		try
		{
			set();
		}
		catch (ArgumentException exception)
		{
			this.Fail(field, exception);
		}
	}

	/// <summary>
	/// Adds what another check refused, as for one print system among all.
	/// </summary>
	/// <param name="other">The other check.</param>
	public void Add(OptionsCheck other)
	{
		ArgumentNullException.ThrowIfNull(other);

		foreach (KeyValuePair<string, string> error in other.errors)
		{
			this.Fail(error.Key, error.Value);
		}
	}

	/// <summary>
	/// Records that a field was refused.
	/// </summary>
	/// <param name="field">The field.</param>
	/// <param name="message">Why.</param>
	public void Fail(string field, string message)
	{
		this.errors.TryAdd(field, message);
	}

	/// <summary>
	/// Records that a field was refused, with the library's reason.
	/// </summary>
	/// <param name="field">The field.</param>
	/// <param name="exception">The library's refusal.</param>
	public void Fail(string field, ArgumentException exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		this.Fail(field, OptionsCheck.Explain(exception));
	}

	/// <summary>
	/// Reads a printer's URI from a field, as the library's options take them: absolute, <c>ipp</c>, <c>ipps</c>,
	/// <c>http</c> or <c>https</c>.
	/// </summary>
	/// <param name="field">The field.</param>
	/// <param name="text">What was typed.</param>
	/// <returns>The URI, or null if it isn't one, which is recorded.</returns>
	public Uri? ReadPrinterUri(string field, string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if (Uri.TryCreate(text.Trim(), UriKind.Absolute, out Uri? uri)
			&& uri.Scheme is "ipp" or "ipps" or "http" or "https")
		{
			return uri;
		}

		this.Fail(field, DemoStrings.FormatPrinterUriInvalid(text));

		return null;
	}

	/// <summary>
	/// Reads a printer's address on port 9100 from a field: an absolute <c>socket</c> URI. The library checks the
	/// rest, such as that it has no path, when the print system is registered.
	/// </summary>
	/// <param name="field">The field.</param>
	/// <param name="text">What was typed.</param>
	/// <returns>The address, or null if it isn't one, which is recorded.</returns>
	public Uri? ReadSocketAddress(string field, string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if (Uri.TryCreate(text.Trim(), UriKind.Absolute, out Uri? uri) && uri.Scheme == "socket")
		{
			return uri;
		}

		this.Fail(field, DemoStrings.FormatSocketAddressInvalid(text));

		return null;
	}

	/// <summary>
	/// Checks that a field holds a SHA-256 fingerprint, recording it if not.
	/// </summary>
	/// <param name="field">The field.</param>
	/// <param name="fingerprint">What was typed.</param>
	/// <returns>Whether it is one.</returns>
	public bool CheckFingerprint(string field, string fingerprint)
	{
		ArgumentNullException.ThrowIfNull(fingerprint);

		if (CupsCertificateTrust.IsFingerprint(fingerprint))
		{
			return true;
		}

		this.Fail(field, DemoStrings.FingerprintInvalid);

		return false;
	}

	/// <summary>
	/// Gives the library's reason for refusing a value, without .NET's "(Parameter …)" and "Actual value was …"
	/// lines, which name its code rather than the field.
	/// </summary>
	/// <param name="exception">The refusal.</param>
	/// <returns>The reason.</returns>
	private static string Explain(ArgumentException exception)
	{
		string message = exception.Message.Split('\n')[0].Trim();

		return OptionsCheck.ParameterSuffix().Replace(message, string.Empty);
	}

	/// <summary>Matches the " (Parameter 'name')" .NET puts after an argument's message.</summary>
	/// <returns>The expression.</returns>
	[GeneratedRegex(@"\s*\(Parameter '[^']*'\)$", RegexOptions.CultureInvariant)]
	private static partial Regex ParameterSuffix();
}
