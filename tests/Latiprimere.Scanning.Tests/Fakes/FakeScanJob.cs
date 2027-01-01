using System.Runtime.CompilerServices;

namespace Latiprimere.Scanning.Tests.Fakes;

/// <summary>
/// An in-memory scan that gives as many pages as it is told to, then ends or fails.
/// </summary>
internal sealed class FakeScanJob : IScanJob
{
	/// <inheritdoc/>
	public string Id { get; } = "scan-7";

	/// <inheritdoc/>
	public string ScannerId { get; } = "scanner-1";

	/// <inheritdoc/>
	public ScanOptions Options { get; set; } = ScanOptions.Default;

	/// <summary>Gets how many pages it gives.</summary>
	public int Pages { get; init; } = 1;

	/// <summary>Gets what it gives, in order, in place of <see cref="Pages"/>, or <see langword="null"/>.</summary>
	public IReadOnlyList<(ScanFormat Format, byte[] Bytes)>? Documents { get; init; }

	/// <summary>Gets an exception thrown after the last page, as for a jam, or <see langword="null"/>.</summary>
	public Exception? FailureAfterPages { get; init; }

	/// <summary>Gets the pages given so far.</summary>
	public List<MemoryStream> Given { get; } = new List<MemoryStream>();

	/// <summary>Gets a value indicating whether its documents' enumerator was disposed.</summary>
	public bool IsEnumeratorDisposed { get; private set; }

	/// <summary>Gets a value indicating whether it was disposed.</summary>
	public bool IsDisposed { get; private set; }

	/// <inheritdoc/>
	public async IAsyncEnumerable<ScannedDocument> GetDocumentsAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		try
		{
			for (int number = 1; number <= (this.Documents?.Count ?? this.Pages); number++)
			{
				await Task.Yield();
				cancellationToken.ThrowIfCancellationRequested();
				(ScanFormat format, byte[] bytes) = this.Documents?[number - 1] ?? (this.Options.Format, [(byte)number]);
				this.Given.Add(new MemoryStream(bytes));

				yield return new ScannedDocument { Number = number, Format = format, Content = this.Given[^1] };
			}

			if (this.FailureAfterPages is not null)
			{
				throw this.FailureAfterPages;
			}
		}
		finally
		{
			this.IsEnumeratorDisposed = true;
		}
	}

	/// <inheritdoc/>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(this.Given.Count < this.Pages);
	}

	/// <inheritdoc/>
	public ValueTask DisposeAsync()
	{
		this.IsDisposed = true;

		return ValueTask.CompletedTask;
	}
}
