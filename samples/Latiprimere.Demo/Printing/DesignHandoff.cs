namespace Latiprimere.Demo.Printing;

/// <summary>
/// A template the Designer page hands to the Printers page, whose next Print tab opened takes it, to preview and
/// print it there (ADR 0081, D1).
/// </summary>
internal sealed class DesignHandoff
{
	/// <summary>
	/// Raised when a template is offered, so the window can open the Printers page.
	/// </summary>
	public event EventHandler? Offered;

	/// <summary>Gets the template file offered and not yet taken, or <see langword="null"/>.</summary>
	public string? Pending { get; private set; }

	/// <summary>
	/// Offers a template, saved to a file.
	/// </summary>
	/// <param name="templatePath">The template's file.</param>
	public void Offer(string templatePath)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(templatePath);

		this.Pending = templatePath;
		this.Offered?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Takes the template offered, if there is one, so only one Print tab opens it.
	/// </summary>
	/// <returns>Its file, or <see langword="null"/>.</returns>
	public string? Take()
	{
		string? pending = this.Pending;
		this.Pending = null;

		return pending;
	}
}
