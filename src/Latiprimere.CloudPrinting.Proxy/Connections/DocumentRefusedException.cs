namespace Latiprimere.CloudPrinting.Proxy.Connections;

/// <summary>
/// The office can't print a job's document, whatever is tried, so the job ends.
/// </summary>
internal sealed class DocumentRefusedException : Exception
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentRefusedException"/> class.
	/// </summary>
	/// <param name="message">Why, as the cloud end is told.</param>
	/// <param name="innerException">What failed, if anything did.</param>
	internal DocumentRefusedException(string message, Exception? innerException = null)
		: base(message, innerException)
	{
	}
}
