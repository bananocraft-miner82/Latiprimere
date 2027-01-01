using System.Runtime.CompilerServices;
using Latiprimere.FakeEsclScanner;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// An in-memory scan: gives its pages, waits where it is told to, then ends or fails.
/// </summary>
internal sealed class OfficeScanJob : IScanJob
{
	/// <inheritdoc/>
	public string Id { get; } = "scan-7";

	/// <inheritdoc/>
	public string ScannerId { get; } = "test:office";

	/// <inheritdoc/>
	public ScanOptions Options { get; set; } = ScanOptions.Default;

	/// <summary>Gets the pages, or by default one small JPEG.</summary>
	public IReadOnlyList<byte[]> Pages { get; init; } = [OfficeScanJob.MakePage(1)];

	/// <summary>Gets what kind of pages they are said to be.</summary>
	public ScanFormat Format { get; init; } = ScanFormat.Jpeg;

	/// <summary>Gets a value indicating whether it waits after its pages until it is cancelled, as a slow scanner
	/// does.</summary>
	public bool Hangs { get; init; }

	/// <summary>Gets what it fails with after its pages, or <see langword="null"/>.</summary>
	public Exception? Failure { get; init; }

	/// <summary>Gets what disposing it fails with, or <see langword="null"/>.</summary>
	public Exception? DisposeFailure { get; init; }

	/// <summary>Gets what disposing it waits for, as for a scanner that takes its time to stop.</summary>
	public Task Release { get; init; } = Task.CompletedTask;

	/// <summary>Gets a value indicating whether it was disposed.</summary>
	public bool IsDisposed { get; private set; }

	/// <summary>
	/// Makes a small page, which its height tells from others.
	/// </summary>
	/// <param name="number">Its number.</param>
	/// <returns>The JPEG, 80 pixels wide and 100 and its number high.</returns>
	public static byte[] MakePage(int number)
	{
		return FakePages.CreateJpeg(number, 80, 100 + number, 300, 300, true);
	}

	/// <inheritdoc/>
	public async IAsyncEnumerable<ScannedDocument> GetDocumentsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		for (int index = 0; index < this.Pages.Count; index++)
		{
			await Task.Yield();
			cancellationToken.ThrowIfCancellationRequested();

			yield return new ScannedDocument { Number = index + 1, Format = this.Format, Content = new MemoryStream(this.Pages[index]) };
		}

		if (this.Hangs)
		{
			await Task.Delay(Timeout.Infinite, cancellationToken);
		}

		if (this.Failure is not null)
		{
			throw this.Failure;
		}
	}

	/// <inheritdoc/>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(true);
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		await this.Release;
		this.IsDisposed = true;

		if (this.DisposeFailure is not null)
		{
			throw this.DisposeFailure;
		}
	}
}
