namespace Latiprimere.CloudPrinting.Proxy.Mapping;

/// <summary>
/// The kinds of document, as IPP names them.
/// </summary>
internal static class DocumentFormats
{
	/// <summary>
	/// Gets a format's MIME type.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <returns>The type, or <see langword="null"/> for a format this version doesn't know.</returns>
	internal static string? ToMimeType(DocumentFormat format)
	{
		return format switch
		{
			DocumentFormat.Pdf  => "application/pdf",
			DocumentFormat.Raw  => "application/octet-stream",
			DocumentFormat.Jpeg => "image/jpeg",
			DocumentFormat.Png  => "image/png",
			DocumentFormat.Text => "text/plain",
			_                   => null
		};
	}

	/// <summary>
	/// Reads a MIME type.
	/// </summary>
	/// <param name="mimeType">The type.</param>
	/// <returns>The format, or <see langword="null"/> if it isn't one that is printed.</returns>
	internal static DocumentFormat? FromMimeType(string? mimeType)
	{
		// Without its parameters: IPP's text is in the job's character set, which is UTF-8 here
		return mimeType?.Split(';')[0].Trim().ToUpperInvariant() switch
		{
			"APPLICATION/PDF"          => DocumentFormat.Pdf,
			"APPLICATION/OCTET-STREAM" => DocumentFormat.Raw,
			"IMAGE/JPEG"               => DocumentFormat.Jpeg,
			"IMAGE/PNG"                => DocumentFormat.Png,
			"TEXT/PLAIN"               => DocumentFormat.Text,
			_                          => null
		};
	}
}
