namespace Latiprimere;

/// <summary>
/// Leaves credentials out of printer IDs that are shown in messages or recorded in telemetry.
/// </summary>
/// <remarks>
/// Compiled into Latiprimere too, from the same source, for its telemetry.
/// </remarks>
internal static class PrinterIdRedaction
{
	/// <summary>
	/// Leaves out the user name and password of an address in a printer ID, such as <c>ipp:ipps://user:secret@host/</c>.
	/// </summary>
	/// <param name="printerId">The printer ID, as the application or a print system gave it: an application's ID is
	/// used before any print system has refused one with credentials in it.</param>
	/// <returns>The ID, without the text between its address's <c>//</c> and the last <c>@</c> before the path.</returns>
	internal static string WithoutUserInfo(string printerId)
	{
		int start = printerId.IndexOf("//", StringComparison.Ordinal);

		if (start < 0)
		{
			return printerId;
		}

		start += 2;
		int end = printerId.IndexOfAny(['/', '?', '#'], start);
		int at = (end < 0 ? printerId.AsSpan(start) : printerId.AsSpan(start, end - start)).LastIndexOf('@');

		return at < 0 ? printerId : string.Concat(printerId.AsSpan(0, start), printerId.AsSpan(start + at + 1));
	}
}
