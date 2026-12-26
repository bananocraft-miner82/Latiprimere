using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.Typing;

/// <summary>
/// The words of the text box on the pages, each in its own style, as wide and as tall as the page shows them.
/// </summary>
/// <param name="box">The text box.</param>
internal sealed class TypingPresenter(TypingBox box) : TextPresenter
{
	/// <summary>A placeholder's colour, as the pages show it.</summary>
	private static readonly IBrush PlaceholderBrush = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.FromRgb(0x15, 0x65, 0xC0));

	/// <summary>The width the lines can have.</summary>
	private double width = double.PositiveInfinity;

	/// <summary>
	/// Lays the words out again, as when their styles or the zoom change.
	/// </summary>
	public void ShowAgain()
	{
		this.InvalidateTextLayout();
	}

	/// <inheritdoc/>
	protected override Size MeasureOverride(Size availableSize)
	{
		this.width = availableSize.Width;

		return base.MeasureOverride(availableSize);
	}

	/// <inheritdoc/>
	protected override TextLayout CreateTextLayout()
	{
		TypedText typed = box.Typed;
		TextStyle around = box.Around;
		string text = this.Text ?? string.Empty;
		string composing = this.PreeditText ?? string.Empty;
		int caret = Math.Clamp(this.CaretIndex, 0, text.Length);
		List<ValueSpan<TextRunProperties>> spans = new List<ValueSpan<TextRunProperties>>();
		double line = 0;
		bool isEven = true;

		void add(int start, int length, TextStyle style, bool isPlaceholder, bool isComposing)
		{
			if (length <= 0)
			{
				return;
			}

			double tall = style.Size * style.LineHeight * box.Scale;
			isEven &= line == 0 || Math.Abs(tall - line) < 0.001;
			line = Math.Max(line, tall);
			spans.Add(new ValueSpan<TextRunProperties>(start, length, TypingPresenter.Properties(style, box.Scale, isPlaceholder, isComposing)));
		}

		// The words may be ahead of their styles for a moment, as they're typed
		if (typed.Text.Length == text.Length)
		{
			IReadOnlyList<(int Start, int Length)> placeholders = typed.Placeholders();

			foreach ((int start, int length, TextStyle? style) in typed.Stretches(0, text.Length))
			{
				TextStyle shown = style ?? around;

				foreach ((int from, int count, bool isPlaceholder) in TypingPresenter.Split(start, length, placeholders))
				{
					// What an input method is composing goes at the caret, before it's text
					int before = composing.Length == 0 ? count : Math.Clamp(caret - from, 0, count);
					add(from, before, shown, isPlaceholder, isComposing: false);
					add(from + before + composing.Length, count - before, shown, isPlaceholder, isComposing: false);
				}
			}
		}

		TextStyle first = typed.StyleAt(0) ?? around;
		add(caret, composing.Length, typed.Text.Length == text.Length ? typed.StyleAt(caret) ?? around : first, isPlaceholder: false, isComposing: true);
		spans.Sort((one, other) => one.Start.CompareTo(other.Start));

		return new TextLayout(
			text.Insert(caret, composing),
			TypingFonts.For(first),
			first.Size * box.Scale,
			TypingPresenter.Brush(first),
			this.TextAlignment,
			this.TextWrapping,
			maxWidth: this.width,
			letterSpacing: typed.Stretches(0, typed.Text.Length).All(stretch => (stretch.Style ?? around).LetterSpacing == first.LetterSpacing) ? first.LetterSpacing.Points * box.Scale : 0,
			lineHeight: spans.Count == 0 ? first.Size * first.LineHeight * box.Scale : isEven ? line : double.NaN,
			textStyleOverrides: spans);
	}

	/// <summary>
	/// Splits a stretch of one style where placeholders begin and end.
	/// </summary>
	/// <param name="start">Its first character.</param>
	/// <param name="length">How many.</param>
	/// <param name="placeholders">The text's placeholders.</param>
	/// <returns>Each part, and whether it's a placeholder's.</returns>
	private static IEnumerable<(int Start, int Length, bool IsPlaceholder)> Split(int start, int length, IReadOnlyList<(int Start, int Length)> placeholders)
	{
		int at = start;
		int end = start + length;

		foreach ((int from, int count) in placeholders.Where(placeholder => placeholder.Start < end && placeholder.Start + placeholder.Length > start))
		{
			if (from > at)
			{
				yield return (at, from - at, false);
				at = from;
			}

			int last = Math.Min(end, from + count);
			yield return (at, last - at, true);
			at = last;
		}

		if (at < end)
		{
			yield return (at, end - at, false);
		}
	}

	/// <summary>
	/// Gets how a style is drawn.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <param name="scale">Device-independent pixels in a point.</param>
	/// <param name="isPlaceholder">Whether it's a placeholder's, shown in their colour.</param>
	/// <param name="isComposing">Whether an input method is composing it, which is underlined.</param>
	/// <returns>The properties of its run.</returns>
	private static GenericTextRunProperties Properties(TextStyle style, double scale, bool isPlaceholder, bool isComposing)
	{
		TextDecorationCollection decorations = new TextDecorationCollection();

		if (style.IsUnderlined || isComposing)
		{
			decorations.AddRange(TextDecorations.Underline);
		}

		if (style.IsStrikethrough)
		{
			decorations.AddRange(TextDecorations.Strikethrough);
		}

		return new GenericTextRunProperties(
			TypingFonts.For(style),
			style.Size * scale,
			decorations.Count == 0 ? null : decorations,
			isPlaceholder ? TypingPresenter.PlaceholderBrush : TypingPresenter.Brush(style));
	}

	/// <summary>
	/// Gets the brush for a style's colour.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <returns>The brush.</returns>
	private static Avalonia.Media.Immutable.ImmutableSolidColorBrush Brush(TextStyle style)
	{
		return new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.FromRgb(style.Color.Red, style.Color.Green, style.Color.Blue));
	}
}
