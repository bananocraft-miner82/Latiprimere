using Latiprimere.CloudPrinting.Proxy.Resources;

namespace Latiprimere.CloudPrinting.Proxy.Connections;

/// <summary>
/// A document that has to be of the format it is said to be. Many printers look at what they get instead of at what it
/// is called, so commands to a printer could otherwise be sent as a PDF or as text.
/// </summary>
internal sealed class CheckedDocumentStream : Stream
{
	private const int StartBytes = 64;                      // How much is looked at to tell the format
	private const int WordBytes = 5;                        // How much of a text's first words tells a printer's language

	private readonly Stream inner;                          // The document
	private readonly DocumentFormat format;                 // What it is said to be
	private readonly byte[] start = new byte[CheckedDocumentStream.StartBytes]; // How it begins
	private int startLength = -1;                           // How much of that there is; -1 before it is read
	private int startRead;                                  // How much of that was given
	private readonly byte[] words = new byte[CheckedDocumentStream.WordBytes]; // How a text begins, after any space
	private int wordsLength;                                // How much of that there is

	/// <summary>
	/// Initialises a new instance of the <see cref="CheckedDocumentStream"/> class.
	/// </summary>
	/// <param name="inner">The document, which isn't disposed.</param>
	/// <param name="format">What it is said to be.</param>
	internal CheckedDocumentStream(Stream inner, DocumentFormat format)
	{
		this.inner = inner;
		this.format = format;
	}

	/// <inheritdoc/>
	public override bool CanRead
	{
		get
		{
			return true;
		}
	}

	/// <inheritdoc/>
	public override bool CanSeek
	{
		get
		{
			return false;
		}
	}

	/// <inheritdoc/>
	public override bool CanWrite
	{
		get
		{
			return false;
		}
	}

	/// <inheritdoc/>
	public override long Length
	{
		get
		{
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc/>
	public override long Position
	{
		get
		{
			throw new NotSupportedException();
		}
		set
		{
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc/>
	public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		if (this.startLength < 0)
		{
			this.startLength = await this.inner.ReadAtLeastAsync(this.start, this.start.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);

			if (!CheckedDocumentStream.IsStart(this.format, this.start.AsSpan(0, this.startLength)))
			{
				throw new DocumentRefusedException(ExceptionMessages.DocumentNotOfItsFormat);
			}
		}

		int read;

		if (this.startRead < this.startLength)
		{
			read = Math.Min(buffer.Length, this.startLength - this.startRead);
			this.start.AsMemory(this.startRead, read).CopyTo(buffer);
			this.startRead += read;
		}
		else
		{
			read = await this.inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
		}

		return this.format == DocumentFormat.Text && (CheckedDocumentStream.HasCommand(buffer.Span[..read]) || this.IsPrinterLanguage(buffer.Span[..read]))
			? throw new DocumentRefusedException(ExceptionMessages.DocumentNotOfItsFormat)
			: read;
	}

	/// <inheritdoc/>
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		return this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public override void Flush()
	{
		// Nothing is written
	}

	/// <inheritdoc/>
	public override long Seek(long offset, SeekOrigin origin)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public override void SetLength(long value)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public override void Write(byte[] buffer, int offset, int count)
	{
		throw new NotSupportedException();
	}

	/// <summary>
	/// Tells whether a document begins as its format does.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <param name="start">How it begins.</param>
	/// <returns>Whether it does.</returns>
	private static bool IsStart(DocumentFormat format, ReadOnlySpan<byte> start)
	{
		return format switch
		{
			// Some programs write a byte order mark or an empty line first
			DocumentFormat.Pdf  => start.TrimStart((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF, (byte)' ', (byte)'\t', (byte)'\r', (byte)'\n']).StartsWith("%PDF-"u8),
			DocumentFormat.Jpeg => start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]),
			DocumentFormat.Png  => start.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]),
			_                   => true
		};
	}

	/// <summary>
	/// Tells whether a text begins as a printer's own language does, of those that are written in plain characters: PJL,
	/// PostScript, and the ZPL and CPCL of label printers. A printer that looks at what it gets would run it.
	/// </summary>
	/// <param name="next">What comes next of the text.</param>
	/// <returns>Whether it does, as far as was read.</returns>
	private bool IsPrinterLanguage(ReadOnlySpan<byte> next)
	{
		if (this.wordsLength == this.words.Length)
		{
			return false;
		}

		// Space before it, however much, doesn't stop a printer
		foreach (byte value in next)
		{
			if (this.wordsLength == 0 && value is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or (byte)'\f' or 0xEF or 0xBB or 0xBF)
			{
				continue;
			}

			this.words[this.wordsLength++] = value;

			if (this.wordsLength == this.words.Length)
			{
				break;
			}
		}

		ReadOnlySpan<byte> begun = this.words.AsSpan(0, this.wordsLength);

		return begun.StartsWith("%!"u8)
			|| begun.StartsWith("@PJL"u8)
			|| begun.StartsWith("! 0 "u8)
			|| (begun.Length >= 3 && begun[0] is (byte)'^' or (byte)'~' && char.IsAsciiLetter((char)begun[1]) && char.IsAsciiLetterOrDigit((char)begun[2]));
	}

	/// <summary>
	/// Tells whether text has a control character other than a tab, line end or page end. Most printers' own languages
	/// begin with one.
	/// </summary>
	/// <param name="text">The text, in UTF-8.</param>
	/// <returns>Whether it has.</returns>
	private static bool HasCommand(ReadOnlySpan<byte> text)
	{
		foreach (byte value in text)
		{
			if (value < 0x20 && value is not ((byte)'\t' or (byte)'\n' or (byte)'\r' or (byte)'\f'))
			{
				return true;
			}
		}

		return false;
	}
}
