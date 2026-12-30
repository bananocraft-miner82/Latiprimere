namespace Latiprimere;

/// <summary>
/// An exception's message as a person can read it.
/// </summary>
internal static class ErrorText
{
	/// <summary>
	/// Gives why a value was refused, without the " (Parameter 'name')" .NET puts after the message, and the line
	/// "Actual value was" under it, which name code rather than anything on the screen.
	/// </summary>
	/// <param name="exception">The exception; one that isn't about an argument gives its message as it is.</param>
	/// <returns>The reason.</returns>
	internal static string Describe(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		string message = exception.Message;

		if (exception is not ArgumentException { ParamName: string name })
		{
			return message;
		}

		int suffix = message.LastIndexOf($" (Parameter '{name}')", StringComparison.Ordinal);

		return suffix > 0 ? message[..suffix] : message;
	}
}
