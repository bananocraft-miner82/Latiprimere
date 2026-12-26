namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A property that's a font family, chosen from the standard ones, the document's and the computer's (ADR 0089,
/// D10): a text style's family, or the family its family falls back to.
/// </summary>
internal sealed class FontDesignProperty : DesignProperty
{
	/// <summary>Reads the style's family from a document.</summary>
	private readonly Func<DesignDocument, FontFamily> read;

	/// <summary>Makes a document with the style's family changed.</summary>
	private readonly Func<DesignDocument, FontFamily, DesignDocument> write;

	/// <summary>
	/// Initialises a new instance of the <see cref="FontDesignProperty"/> class.
	/// </summary>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="read">Reads the style's family from a document.</param>
	/// <param name="write">Makes a document with the style's family changed.</param>
	/// <param name="isFallback">Whether it's the family the style's family falls back to, rather than the style's
	/// family.</param>
	public FontDesignProperty(string group, string name, Func<DesignDocument, FontFamily> read, Func<DesignDocument, FontFamily, DesignDocument> write, bool isFallback)
		: base(group, name, null)
	{
		ArgumentNullException.ThrowIfNull(read);
		ArgumentNullException.ThrowIfNull(write);

		this.read = read;
		this.write = write;
		this.IsFallback = isFallback;
	}

	/// <summary>Gets a value indicating whether it's the family the style's family falls back to.</summary>
	public bool IsFallback { get; }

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
	/// Reads the style's family.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The family.</returns>
	public FontFamily Family(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		return this.read(document);
	}

	/// <summary>
	/// Reads the property's value: the style's family, or the one it falls back to first.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The family, or <see langword="null"/> for a fallback where there's none.</returns>
	public FontFamily? Read(DesignDocument document)
	{
		FontFamily family = this.Family(document);

		return !this.IsFallback ? family : family.Fallbacks.Count > 0 ? family.Fallbacks[0] : null;
	}

	/// <summary>
	/// Makes a copy of a document with a family chosen: the style's, with a family it took the place of changed
	/// everywhere; or the one the style's family falls back to, which changes that family everywhere.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="family">The family chosen, or <see langword="null"/> for no fallback.</param>
	/// <param name="replaced">The document's family the chosen one takes the place of, as a face added to it does,
	/// or <see langword="null"/>.</param>
	/// <returns>The new document.</returns>
	public DesignDocument Write(DesignDocument document, FontFamily? family, FontFamily? replaced = null)
	{
		ArgumentNullException.ThrowIfNull(document);

		if (this.IsFallback)
		{
			FontFamily own = this.Family(document);

			return DesignFonts.Replace(document, own, family is null ? own.WithFallbacks() : own.WithFallbacks(family));
		}

		ArgumentNullException.ThrowIfNull(family);

		return this.write(replaced is null ? document : DesignFonts.Replace(document, replaced, family), family);
	}

	/// <inheritdoc/>
	private protected override object? ValueIn(DesignDocument document)
	{
		return this.Read(document)?.Name;
	}
}
