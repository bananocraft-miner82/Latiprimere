using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property that's a number, in a box with up and down, which change the document at once.
/// </summary>
/// <param name="property">The property, whose <see cref="TextDesignProperty.Input"/> is a
/// <see cref="NumberInput"/>.</param>
/// <param name="change">Makes a change to the document, giving why it was refused.</param>
internal sealed class NumberPropertyEditorViewModel(TextDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change)
	: TextPropertyEditorViewModel(property, change), INumberBox
{
	/// <inheritdoc/>
	public string? Unit
	{
		get
		{
			return this.Input.Unit;
		}
	}

	/// <inheritdoc/>
	public string AccessibleName
	{
		get
		{
			return this.Name;
		}
	}

	/// <summary>Gets what the number may be.</summary>
	private NumberInput Input
	{
		get
		{
			return (NumberInput)this.TextProperty.Input!;
		}
	}

	/// <inheritdoc/>
	public void Step(bool up, bool fine)
	{
		// Several elements each step from their own, so those that differ keep their differences, and one with no size of
		// its own starts from the one it has on the page
		if (this.Property.Parts.Count > 0 && this.Text == this.Shown && this.Text.Length == 0 && !this.IsCleared)
		{
			this.Change(document => this.Property.Parts.Cast<TextDesignProperty>().Aggregate(document, (changed, part) =>
			{
				string now = part.Read(changed);

				return ((NumberInput)part.Input!).Stepped(now, up, fine) is string stepped && stepped != now ? part.Write(changed, stepped) : changed;
			}));

			return;
		}

		if (this.Input.Stepped(this.Text, up, fine) is not string next)
		{
			return;
		}

		this.Text = next;
		this.Commit();

		if (this.Error is string why)
		{
			// Refused, as where there's no more room: it stops where it was, and says why
			this.Text = this.Shown;
			this.Error = why;
		}
	}
}
