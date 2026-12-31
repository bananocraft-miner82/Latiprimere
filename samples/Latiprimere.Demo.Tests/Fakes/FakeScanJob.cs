using System.Runtime.CompilerServices;
using Latiprimere.Scanning;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A scan that gives as many small JPEG pages as the test sets, then ends, fails or waits.
/// </summary>
internal sealed class FakeScanJob : IScanJob
{
	/// <summary>A JPEG's headers, at 100 dpi and 1 by 1 pixels in grey, with no picture: all that saving it in a PDF reads.</summary>
	public static readonly byte[] Page = Convert.FromHexString
	(
		"FFD8"
		+ "FFE000104A46494600010101006400640000"
		+ "FFC0000B080001000101011100"
		+ "FFDA0008010100003F00"
		+ "00"
		+ "FFD9"
	);

	/// <summary>Gets or sets how many pages it gives.</summary>
	public int Pages { get; set; } = 2;

	/// <summary>Gets or sets what it fails with after its pages, or null.</summary>
	public Exception? Failure { get; set; }

	/// <summary>Gets or sets a value indicating whether it waits after its pages until it is cancelled.</summary>
	public bool Waits { get; set; }

	/// <summary>Gets a value indicating whether it was disposed, which ends it at a scanner.</summary>
	public bool IsDisposed { get; private set; }

	/// <inheritdoc/>
	public string Id { get; } = "1";

	/// <inheritdoc/>
	public string ScannerId { get; } = FakeScanServices.ScannerId;

	/// <inheritdoc/>
	public ScanOptions Options { get; } = ScanOptions.Default;

	/// <inheritdoc/>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(true);
	}

	/// <inheritdoc/>
	public ValueTask DisposeAsync()
	{
		this.IsDisposed = true;

		return ValueTask.CompletedTask;
	}

	/// <inheritdoc/>
	public async IAsyncEnumerable<ScannedDocument> GetDocumentsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		for (int number = 1; number <= this.Pages; number++)
		{
			await Task.Yield();

			yield return new ScannedDocument { Number = number, Format = ScanFormat.Jpeg, Content = new MemoryStream(FakeScanJob.Page) };
		}

		if (this.Waits)
		{
			await Task.Delay(Timeout.Infinite, cancellationToken);
		}

		if (this.Failure != null)
		{
			throw this.Failure;
		}
	}
}
