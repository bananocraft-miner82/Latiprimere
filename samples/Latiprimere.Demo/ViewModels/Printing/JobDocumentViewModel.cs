namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// A document added to the job on the Print tab, as it was set up then, to print with the others in one job
/// (ADR 0087).
/// </summary>
internal sealed class JobDocumentViewModel
{
	private readonly Func<OpenedContent> open; // Opens it, each time the job is printed

	/// <summary>
	/// Initialises a new instance of the <see cref="JobDocumentViewModel"/> class.
	/// </summary>
	/// <param name="name">What it is called: the file's name, or the sample's.</param>
	/// <param name="format">Its format.</param>
	/// <param name="open">Opens it.</param>
	public JobDocumentViewModel(string name, DocumentFormat format, Func<OpenedContent> open)
	{
		ArgumentNullException.ThrowIfNull(name);
		ArgumentNullException.ThrowIfNull(open);

		this.Name = name;
		this.Format = format;
		this.open = open;
	}

	/// <summary>Gets what it is called.</summary>
	public string Name { get; }

	/// <summary>Gets its format.</summary>
	public DocumentFormat Format { get; }

	/// <summary>Gets its format, as shown.</summary>
	public string FormatText
	{
		get
		{
			return Presentation.DisplayNames.For(this.Format);
		}
	}

	/// <summary>
	/// Opens it, to print. The caller disposes what it gives once the job is submitted.
	/// </summary>
	/// <returns>The document, open.</returns>
	public OpenedContent Open()
	{
		return this.open();
	}
}
