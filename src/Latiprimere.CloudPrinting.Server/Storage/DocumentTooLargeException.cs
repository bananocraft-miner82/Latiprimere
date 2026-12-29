namespace Latiprimere.CloudPrinting.Server.Storage;

/// <summary>
/// Stops a document larger than the application takes as it is read. It never leaves the package.
/// </summary>
internal sealed class DocumentTooLargeException : IOException
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentTooLargeException"/> class.
	/// </summary>
	internal DocumentTooLargeException()
		: base("The document is larger than the application takes.")
	{
	}
}
