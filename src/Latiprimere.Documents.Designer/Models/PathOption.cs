namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// A property of the model offered for a path.
/// </summary>
/// <param name="Text">What's written for it, such as <c>Lines</c> or <c>{{Logo}}</c>.</param>
/// <param name="Description">It and what it holds, such as "Lines (list)".</param>
internal sealed record PathOption(string Text, string Description)
{
	/// <summary>
	/// Gives what's written, which an editable list searches and puts in its box.
	/// </summary>
	/// <returns><see cref="Text"/>.</returns>
	public override string ToString()
	{
		return this.Text;
	}
}
