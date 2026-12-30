namespace Latiprimere.Scanning.Tests.Fakes;

/// <summary>
/// A page whose reader cancels just as its last byte arrives.
/// </summary>
internal sealed class CancelingStream : MemoryStream
{
	private readonly CancellationTokenSource source; // What is cancelled

	/// <summary>
	/// Initialises a new instance of the <see cref="CancelingStream"/> class.
	/// </summary>
	/// <param name="bytes">The page.</param>
	/// <param name="source">What to cancel once it is read.</param>
	internal CancelingStream(byte[] bytes, CancellationTokenSource source)
		: base(bytes)
	{
		this.source = source;
	}

	/// <inheritdoc/>
	public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
	{
		await base.CopyToAsync(destination, bufferSize, cancellationToken);
		await this.source.CancelAsync();
	}
}
