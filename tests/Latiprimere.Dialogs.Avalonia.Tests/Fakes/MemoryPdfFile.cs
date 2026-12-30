using Latiprimere.Dialogs.Avalonia.Printing;

namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// A file in memory, which may be there already, and may fail to open or to be written.
/// </summary>
internal sealed class MemoryPdfFile : IPdfFile
{
	/// <inheritdoc/>
	public string Name { get; init; } = "Invoice.pdf";

	/// <inheritdoc/>
	public string? LocalPath { get; init; } = "/home/me/Invoice.pdf";

	/// <summary>Gets what is in the file, from before or as it was written.</summary>
	public byte[] Content { get; private set; } = [9, 9];

	/// <summary>Gets or sets what waits before the file opens, or <see langword="null"/>.</summary>
	public Task? Opening { get; set; }

	/// <summary>Gets what opening it fails with, or <see langword="null"/>.</summary>
	public Exception? OpenFailure { get; init; }

	/// <summary>Gets a value indicating whether writing it fails, as on a full disk.</summary>
	public bool IsFull { get; init; }

	/// <summary>Gets how many times it was opened.</summary>
	public int Opened { get; private set; }

	/// <inheritdoc/>
	public async Task<Stream> OpenWriteAsync()
	{
		this.Opened++;

		if (this.Opening is not null)
		{
			await this.Opening;
		}

		if (this.OpenFailure is not null)
		{
			throw this.OpenFailure;
		}

		this.Content = [];

		// A stream of a fixed size refuses what doesn't fit
		return this.IsFull ? new MemoryStream(new byte[1]) : new KeptStream(content => this.Content = content);
	}

	/// <summary>
	/// A stream that hands on what was written once it is disposed, as a file has it only then.
	/// </summary>
	/// <param name="keep">Takes what was written.</param>
	private sealed class KeptStream(Action<byte[]> keep) : MemoryStream
	{
		/// <inheritdoc/>
		protected override void Dispose(bool disposing)
		{
			keep(this.ToArray());
			base.Dispose(disposing);
		}
	}
}
