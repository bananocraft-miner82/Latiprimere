namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A property edited as text, such as a length, a colour or a placeholder's path, read back when it's changed.
/// </summary>
internal sealed class TextDesignProperty : DesignProperty
{
	/// <summary>Reads the value from a document.</summary>
	private readonly Func<DesignDocument, string> read;

	/// <summary>Makes a document with the value changed, or <see langword="null"/> if it can't be changed.</summary>
	private readonly Func<DesignDocument, string, DesignDocument>? write;

	/// <summary>
	/// Initialises a new instance of the <see cref="TextDesignProperty"/> class.
	/// </summary>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="hint">How to give its value, such as its unit, or <see langword="null"/>.</param>
	/// <param name="read">Reads the value from a document.</param>
	/// <param name="write">Makes a document with the value changed, throwing <see cref="FormatException"/> or
	/// <see cref="ArgumentException"/> for text that isn't a value; <see langword="null"/> if it can't be
	/// changed.</param>
	public TextDesignProperty(string group, string name, string? hint, Func<DesignDocument, string> read, Func<DesignDocument, string, DesignDocument>? write)
		: base(group, name, hint)
	{
		ArgumentNullException.ThrowIfNull(read);

		this.read = read;
		this.write = write;
	}

	/// <summary>Gets what sort of value it takes, which its editor is made for, or <see langword="null"/> for any
	/// text.</summary>
	public PropertyInput? Input { get; init; }

	/// <summary>Gets a value indicating whether the value may run over several lines, as a text element's does.</summary>
	public bool IsMultiline { get; init; }

	/// <inheritdoc/>
	public override DesignPropertyKind Kind
	{
		get
		{
			return DesignPropertyKind.Text;
		}
	}

	/// <inheritdoc/>
	public override bool IsReadOnly
	{
		get
		{
			return this.write is null;
		}
	}

	/// <summary>
	/// Reads the value from a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The value, as text.</returns>
	public string Read(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		return this.read(document);
	}

	/// <summary>
	/// Makes a copy of a document with the value changed.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="text">The new value, as text.</param>
	/// <returns>The new document.</returns>
	/// <exception cref="FormatException">The text isn't a value.</exception>
	/// <exception cref="ArgumentException">The value is out of range.</exception>
	/// <exception cref="InvalidOperationException">The property can't be changed.</exception>
	public DesignDocument Write(DesignDocument document, string text)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(text);

		if (this.write is null)
		{
			throw new InvalidOperationException(this.Name + " can't be changed here.");
		}

		return this.write(document, text);
	}

	/// <inheritdoc/>
	private protected override object? ValueIn(DesignDocument document)
	{
		return this.Read(document);
	}
}
