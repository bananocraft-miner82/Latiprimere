namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A property that is on or off, such as bold.
/// </summary>
internal sealed class BooleanDesignProperty : DesignProperty
{
	/// <summary>Reads the value from a document.</summary>
	private readonly Func<DesignDocument, bool> read;

	/// <summary>Makes a document with the value changed.</summary>
	private readonly Func<DesignDocument, bool, DesignDocument> write;

	/// <summary>
	/// Initialises a new instance of the <see cref="BooleanDesignProperty"/> class.
	/// </summary>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="read">Reads the value from a document.</param>
	/// <param name="write">Makes a document with the value changed.</param>
	public BooleanDesignProperty(string group, string name, Func<DesignDocument, bool> read, Func<DesignDocument, bool, DesignDocument> write)
		: base(group, name, null)
	{
		ArgumentNullException.ThrowIfNull(read);
		ArgumentNullException.ThrowIfNull(write);

		this.read = read;
		this.write = write;
	}

	/// <inheritdoc/>
	public override DesignPropertyKind Kind
	{
		get
		{
			return DesignPropertyKind.Boolean;
		}
	}

	/// <inheritdoc/>
	public override bool IsReadOnly
	{
		get
		{
			return false;
		}
	}

	/// <summary>
	/// Reads the value from a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The value.</returns>
	public bool Read(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		return this.read(document);
	}

	/// <summary>
	/// Makes a copy of a document with the value changed.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="value">The new value.</param>
	/// <returns>The new document.</returns>
	public DesignDocument Write(DesignDocument document, bool value)
	{
		ArgumentNullException.ThrowIfNull(document);

		return this.write(document, value);
	}

	/// <inheritdoc/>
	private protected override object? ValueIn(DesignDocument document)
	{
		return this.Read(document);
	}
}
