using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Models;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A value offered as a column of a table made from a list.
/// </summary>
internal sealed partial class MakeTableColumnViewModel : ObservableObject
{
	/// <summary>
	/// Makes the choice.
	/// </summary>
	/// <param name="field">The value.</param>
	/// <param name="heading">The heading its column would have.</param>
	/// <param name="isChosen">Whether it starts ticked.</param>
	public MakeTableColumnViewModel(ModelField field, string heading, bool isChosen)
	{
		ArgumentNullException.ThrowIfNull(field);

		this.Field = field;
		this.Heading = heading;
		this.IsChosen = isChosen;
	}

	/// <summary>Gets the value.</summary>
	public ModelField Field { get; }

	/// <summary>Gets the heading its column would have.</summary>
	public string Heading { get; }

	/// <summary>Gets or sets a value indicating whether the table has it as a column.</summary>
	[ObservableProperty]
	public partial bool IsChosen { get; set; }
}
