namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A button in the properties panel, which does something to the element rather than show a value, as choosing an
/// image's picture does (ADR 0081, D7 as amended on 2026-12-20).
/// </summary>
internal sealed class ActionDesignProperty : DesignProperty
{
	/// <summary>Gets whether the button can be used on a document.</summary>
	private readonly Func<DesignDocument, bool> canRun;

	/// <summary>
	/// Initialises a new instance of the <see cref="ActionDesignProperty"/> class.
	/// </summary>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">The button's words, which a screen reader reads too.</param>
	/// <param name="path">The element it acts on.</param>
	/// <param name="action">What it does.</param>
	/// <param name="canRun">Whether it can be used on a document.</param>
	public ActionDesignProperty(string group, string name, ElementPath path, DesignAction action, Func<DesignDocument, bool> canRun)
		: base(group, name, null)
	{
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(canRun);

		this.Path = path;
		this.Action = action;
		this.canRun = canRun;
	}

	/// <summary>Gets the element it acts on.</summary>
	public ElementPath Path { get; }

	/// <summary>Gets what it does.</summary>
	public DesignAction Action { get; }

	/// <inheritdoc/>
	public override DesignPropertyKind Kind
	{
		get
		{
			return DesignPropertyKind.Action;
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
	/// Gets whether the button can be used on a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>Whether it can.</returns>
	public bool CanRun(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		return this.canRun(document);
	}

	/// <inheritdoc/>
	private protected override object? ValueIn(DesignDocument document)
	{
		return null;
	}
}
