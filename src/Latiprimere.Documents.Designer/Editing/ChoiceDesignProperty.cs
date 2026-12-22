namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A property with one of a list of values, such as an alignment or a paper size.
/// </summary>
internal sealed class ChoiceDesignProperty : DesignProperty
{
	/// <summary>Reads the value's index among the choices from a document, or -1 for none of them.</summary>
	private readonly Func<DesignDocument, int> read;

	/// <summary>Makes a document with the choice at an index made.</summary>
	private readonly Func<DesignDocument, int, DesignDocument> write;

	/// <summary>Gets a value indicating whether its choices are fonts, each shown in its own face.</summary>
	public bool ShowsFonts { get; init; }

	/// <summary>
	/// Initialises a new instance of the <see cref="ChoiceDesignProperty"/> class.
	/// </summary>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="choices">The choices, as shown.</param>
	/// <param name="read">Reads the value's index among the choices from a document, or -1 for none of them.</param>
	/// <param name="write">Makes a document with the choice at an index made.</param>
	public ChoiceDesignProperty(string group, string name, IReadOnlyList<string> choices, Func<DesignDocument, int> read, Func<DesignDocument, int, DesignDocument> write)
		: base(group, name, null)
	{
		ArgumentNullException.ThrowIfNull(choices);
		ArgumentNullException.ThrowIfNull(read);
		ArgumentNullException.ThrowIfNull(write);

		this.Choices = choices;
		this.read = read;
		this.write = write;
	}

	/// <summary>Gets the choices, as shown.</summary>
	public IReadOnlyList<string> Choices { get; }

	/// <inheritdoc/>
	public override DesignPropertyKind Kind
	{
		get
		{
			return DesignPropertyKind.Choice;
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
	/// Reads the value's index among the choices from a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The index, or -1 if the value is none of the choices.</returns>
	public int Read(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		return this.read(document);
	}

	/// <summary>
	/// Makes a copy of a document with a choice made.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="index">The choice's index.</param>
	/// <returns>The new document.</returns>
	/// <exception cref="ArgumentOutOfRangeException">There is no choice at the index.</exception>
	public DesignDocument Write(DesignDocument document, int index)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Choices.Count);

		return this.write(document, index);
	}
}
