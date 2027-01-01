using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Latiprimere.Scanning.Dialogs.Avalonia;

/// <summary>
/// The pages the user scanned, in the order they put them in.
/// </summary>
/// <remarks>
/// They are in memory only, as a scan may be confidential. Dispose this when finished, so the memory can be used again.
/// The dialog makes this. Make one yourself to test your own code without a scanner.
/// </remarks>
[SuppressMessage("Naming", "CA1710:Identifiers should have correct suffix", Justification = "It is what it holds: the pages.")]
public sealed class ScannedPages : IReadOnlyList<ScannedPage>, IDisposable
{
	/// <summary>The pages.</summary>
	private readonly IReadOnlyList<ScannedPage> pages;

	/// <summary>
	/// Initialises a new instance of the <see cref="ScannedPages"/> class.
	/// </summary>
	/// <param name="pages">The pages, in order. Disposing this lets go of them.</param>
	/// <exception cref="ArgumentNullException"><paramref name="pages"/> is <see langword="null"/>.</exception>
	public ScannedPages(IReadOnlyList<ScannedPage> pages)
	{
		ArgumentNullException.ThrowIfNull(pages);

		this.pages = pages;
	}

	/// <summary>
	/// Gets how many pages there are: at least one, when the dialog made this.
	/// </summary>
	public int Count
	{
		get
		{
			return this.pages.Count;
		}
	}

	/// <summary>
	/// Gets a page.
	/// </summary>
	/// <param name="index">Its place, from 0.</param>
	/// <returns>The page.</returns>
	/// <exception cref="ArgumentOutOfRangeException">There is no such page.</exception>
	public ScannedPage this[int index]
	{
		get
		{
			ArgumentOutOfRangeException.ThrowIfNegative(index);
			ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.pages.Count);

			return this.pages[index];
		}
	}

	/// <summary>
	/// Saves the pages as one PDF, each turned as the user turned it. The images in it are as the scanner sent
	/// them, unless the user adjusted them.
	/// </summary>
	/// <param name="output">Where to write the PDF, from its position on. It needn't seek, and isn't closed.</param>
	/// <param name="cancellationToken">A token to stop. What was written then isn't a whole PDF.</param>
	/// <returns>A task that completes when the PDF is written.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="output"/> can't be written.</exception>
	/// <exception cref="ObjectDisposedException">The pages are disposed.</exception>
	public async Task SaveAsPdfAsync(Stream output, CancellationToken cancellationToken = default)
	{
		ScanPdfWriter pdf = new ScanPdfWriter(output);

		await using (pdf.ConfigureAwait(false))
		{
			foreach (ScannedPage page in this.pages)
			{
				using Stream jpeg = page.OpenRead();
				await pdf.AddPageAsync(jpeg, page.Resolution, page.Rotation, cancellationToken).ConfigureAwait(false);
			}

			await pdf.CompleteAsync(cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Lets go of the pages. What was already read from one stays usable.
	/// </summary>
	public void Dispose()
	{
		foreach (ScannedPage page in this.pages)
		{
			page.Release();
		}
	}

	/// <inheritdoc/>
	public IEnumerator<ScannedPage> GetEnumerator()
	{
		return this.pages.GetEnumerator();
	}

	/// <inheritdoc/>
	IEnumerator IEnumerable.GetEnumerator()
	{
		return this.GetEnumerator();
	}
}
