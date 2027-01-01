namespace Latiprimere.Rendering.Pdfium;

/// <summary>
/// Looks for a name in a PDF as it is written, keeping none of it.
/// </summary>
internal sealed class NameSearchStream : Stream
{
	private readonly byte[] name;    // What to look for
	private readonly byte[] except;  // What doesn't count, though it starts with the name
	private readonly byte[] tail;    // The end of what was written, where the name may have started
	private int tailLength = 0;      // How much of it is in use

	/// <summary>
	/// Initialises a new instance of the <see cref="NameSearchStream"/> class.
	/// </summary>
	/// <param name="name">What to look for, at least one byte.</param>
	/// <param name="except">What doesn't count, though it starts with the name, such as the name of an empty list.</param>
	internal NameSearchStream(ReadOnlySpan<byte> name, ReadOnlySpan<byte> except)
	{
		ArgumentOutOfRangeException.ThrowIfZero(name.Length);
		ArgumentOutOfRangeException.ThrowIfLessThan(except.Length, name.Length);

		this.name = name.ToArray();
		this.except = except.ToArray();
		this.tail = new byte[except.Length - 1];
	}

	/// <summary>Gets a value indicating whether the name has been written. One in the last few bytes isn't seen, where a
	/// PDF has only its end mark.</summary>
	internal bool IsFound { get; private set; }

	/// <inheritdoc/>
	public override bool CanRead
	{
		get
		{
			return false;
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
			return true;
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
	public override void Write(ReadOnlySpan<byte> buffer)
	{
		if (this.IsFound || buffer.IsEmpty)
		{
			return;
		}

		// The name may be split between this block and the ones before
		int borrowed = Math.Min(buffer.Length, this.tail.Length);
		byte[] seam = [.. this.tail.AsSpan(0, this.tailLength), .. buffer[..borrowed]];
		this.IsFound = this.IsIn(seam) || this.IsIn(buffer);

		// What this block ends with, after what was kept if the block is shorter than that
		ReadOnlySpan<byte> end = buffer.Length >= this.tail.Length ? buffer : seam;
		this.tailLength = Math.Min(end.Length, this.tail.Length);
		end[^this.tailLength..].CopyTo(this.tail);
	}

	/// <inheritdoc/>
	public override void Write(byte[] buffer, int offset, int count)
	{
		this.Write(buffer.AsSpan(offset, count));
	}

	/// <inheritdoc/>
	public override void Flush()
	{
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		throw new NotSupportedException();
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

	/// <summary>
	/// Looks for the name, as far as there is enough after it to tell whether it counts.
	/// </summary>
	/// <param name="written">What was written.</param>
	/// <returns>Whether it is there.</returns>
	private bool IsIn(ReadOnlySpan<byte> written)
	{
		int start = written.IndexOf(this.name);

		while (start >= 0 && written.Length - start >= this.except.Length)
		{
			written = written[start..];

			if (!written.StartsWith(this.except))
			{
				return true;
			}

			written = written[this.name.Length..];
			start = written.IndexOf(this.name);
		}

		return false;
	}
}
