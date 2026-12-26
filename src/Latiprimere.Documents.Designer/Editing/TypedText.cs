using System.Text;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A text element's runs as they're typed (ADR 0081 as amended on 2026-12-26, step 5): one string, as
/// <see cref="TextRuns"/> writes it, with a style for each character, which moves with it as the text is edited.
/// Immutable: each edit gives a new one.
/// </summary>
internal sealed class TypedText
{
	/// <summary>Each character's style, or <see langword="null"/> for the style around the text.</summary>
	private readonly TextStyle?[] styles;

	/// <summary>
	/// Initialises a new instance of the <see cref="TypedText"/> class.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="styles">Each character's style.</param>
	/// <param name="emptyStyle">The style of a text with no characters.</param>
	private TypedText(string text, TextStyle?[] styles, TextStyle? emptyStyle)
	{
		this.Text = text;
		this.styles = styles;
		this.EmptyStyle = emptyStyle;
	}

	/// <summary>Gets the text, with placeholders in braces.</summary>
	public string Text { get; }

	/// <summary>Gets the style kept for what's typed next when there are no characters.</summary>
	public TextStyle? EmptyStyle { get; }

	/// <summary>
	/// Reads runs.
	/// </summary>
	/// <param name="runs">The runs, which <see cref="TextRuns.CanEdit"/>.</param>
	/// <returns>The text.</returns>
	public static TypedText Of(IReadOnlyList<TextRun> runs)
	{
		ArgumentNullException.ThrowIfNull(runs);

		StringBuilder text = new StringBuilder();
		List<TextStyle?> styles = new List<TextStyle?>();

		foreach (TextRun run in runs)
		{
			string part = TextRuns.Format([run]).ReplaceLineEndings("\n");
			text.Append(part);
			styles.AddRange(Enumerable.Repeat(run.Style, part.Length));
		}

		return new TypedText(text.ToString(), styles.ToArray(), runs.Count == 0 ? null : runs[0].Style);
	}

	/// <summary>
	/// Gives the text as runs, each as long as its style goes. Braces that aren't a placeholder, as while one is being
	/// typed, are kept as they are, to be printed.
	/// </summary>
	/// <param name="old">The runs it replaces, whose placeholders' defaults are kept.</param>
	/// <returns>The runs.</returns>
	public TextRun[] ToRuns(IReadOnlyList<TextRun> old)
	{
		ArgumentNullException.ThrowIfNull(old);

		List<Placeholder> known = old.OfType<PlaceholderRun>().Select(run => run.Placeholder).ToList();
		List<TextRun> runs = new List<TextRun>();
		StringBuilder literal = new StringBuilder();
		TextStyle? style = null;
		int at = 0;

		void flush()
		{
			if (literal.Length > 0)
			{
				runs.Add(new PlainTextRun { Text = literal.ToString().ReplaceLineEndings("\n"), Style = style });
				literal.Clear();
			}
		}

		void add(string part, int index)
		{
			if (literal.Length > 0 && !Equals(style, this.styles[index]))
			{
				flush();
			}

			style = this.styles[index];
			literal.Append(part);
		}

		void addUpTo(int end)
		{
			for (; at < end; at++)
			{
				add(this.Text[at].ToString(), at);
			}
		}

		foreach (TextToken token in TextRuns.Tokens(this.Text, isStrict: false))
		{
			addUpTo(token.Start);

			switch (token.Part)
			{
				case string braces:
					add(braces, token.Start);
					break;

				case PageNumberRun number:
					flush();
					runs.Add(number with { Style = this.styles[token.Start] });
					break;

				case Placeholder placeholder:
					flush();

					runs.Add(new PlaceholderRun
					{
						Placeholder = known.Find(existing => existing.Path == placeholder.Path && existing.Format == placeholder.Format) ?? placeholder,
						Style       = this.styles[token.Start]
					});
					break;
			}

			at = token.Start + token.Length;
		}

		addUpTo(this.Text.Length);
		flush();

		return runs.Count == 0 ? [new PlainTextRun { Text = string.Empty, Style = this.EmptyStyle }] : runs.ToArray();
	}

	/// <summary>
	/// Replaces some of the text.
	/// </summary>
	/// <param name="start">The first character replaced.</param>
	/// <param name="removed">How many are.</param>
	/// <param name="inserted">What takes their place.</param>
	/// <param name="style">Its style.</param>
	/// <returns>The new text.</returns>
	public TypedText Replaced(int start, int removed, string inserted, TextStyle? style)
	{
		ArgumentNullException.ThrowIfNull(inserted);
		ArgumentOutOfRangeException.ThrowIfNegative(start);
		ArgumentOutOfRangeException.ThrowIfNegative(removed);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(start + removed, this.Text.Length);

		string text = string.Concat(this.Text.AsSpan(0, start), inserted, this.Text.AsSpan(start + removed));
		TextStyle?[] changed = [.. this.styles[..start], .. Enumerable.Repeat(style, inserted.Length), .. this.styles[(start + removed)..]];

		// Emptied, it goes on in the style it began in
		return new TypedText(text, changed, text.Length > 0 || removed == 0 ? this.EmptyStyle : this.styles[start]);
	}

	/// <summary>
	/// Gives the text as edited somewhere that knows nothing of its styles, as in the properties panel: what's the same
	/// at the start and at the end keeps its styles, and what's new between them takes the style of what it replaces.
	/// </summary>
	/// <param name="text">The new text.</param>
	/// <returns>The text with its styles.</returns>
	public TypedText With(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		int most = Math.Min(text.Length, this.Text.Length);
		int start = text.AsSpan().CommonPrefixLength(this.Text);
		int end = 0;

		while (end < most - start && text[^(end + 1)] == this.Text[^(end + 1)])
		{
			end++;
		}

		int removed = this.Text.Length - start - end;

		return this.Replaced(start, removed, text[start..^end], removed > 0 ? this.styles[start] : this.StyleAt(start));
	}

	/// <summary>
	/// Changes the style of some of the text. A placeholder has one style, so one partly in it's changed whole.
	/// </summary>
	/// <param name="start">The first character.</param>
	/// <param name="length">How many.</param>
	/// <param name="change">Changes a style.</param>
	/// <param name="around">The style around the text, which characters with none of their own have.</param>
	/// <returns>The new text.</returns>
	public TypedText Restyled(int start, int length, Func<TextStyle, TextStyle> change, TextStyle around)
	{
		ArgumentNullException.ThrowIfNull(change);
		ArgumentNullException.ThrowIfNull(around);

		if (this.Text.Length == 0)
		{
			return new TypedText(this.Text, this.styles, change(this.EmptyStyle ?? around));
		}

		(start, length) = this.Whole(start, length);
		TextStyle?[] changed = [.. this.styles];

		for (int index = start; index < start + length; index++)
		{
			// Characters alike share one style, so they're one run
			changed[index] = index > start && ReferenceEquals(this.styles[index], this.styles[index - 1]) ? changed[index - 1] : change(this.styles[index] ?? around);
		}

		return new TypedText(this.Text, changed, this.EmptyStyle);
	}

	/// <summary>
	/// Gets the style of what's typed at a place: that of the character before it, or, at the start of a line, of the
	/// one after it.
	/// </summary>
	/// <param name="index">The place.</param>
	/// <returns>The style.</returns>
	public TextStyle? StyleAt(int index)
	{
		return this.Text.Length == 0 ? this.EmptyStyle
			: index > 0 && (index == this.Text.Length || this.Text[index - 1] != '\n') ? this.styles[index - 1]
			: this.styles[index];
	}

	/// <summary>
	/// Splits some of the text where its style changes.
	/// </summary>
	/// <param name="start">The first character.</param>
	/// <param name="length">How many.</param>
	/// <returns>Each stretch of one style.</returns>
	public IReadOnlyList<(int Start, int Length, TextStyle? Style)> Stretches(int start, int length)
	{
		List<(int Start, int Length, TextStyle? Style)> stretches = new List<(int, int, TextStyle?)>();

		for (int index = start; index < start + length; index++)
		{
			if (stretches.Count > 0 && Equals(stretches[^1].Style, this.styles[index]))
			{
				stretches[^1] = stretches[^1] with { Length = stretches[^1].Length + 1 };
			}
			else
			{
				stretches.Add((index, 1, this.styles[index]));
			}
		}

		return stretches;
	}

	/// <summary>
	/// Finds the placeholders, page numbers included.
	/// </summary>
	/// <returns>Where each is.</returns>
	public IReadOnlyList<(int Start, int Length)> Placeholders()
	{
		return TextRuns.Tokens(this.Text, isStrict: false).Where(token => token.Part is not string).Select(token => (token.Start, token.Length)).ToList();
	}

	/// <summary>
	/// Widens a selection to take in the whole of each placeholder partly in it.
	/// </summary>
	/// <param name="start">Its first character.</param>
	/// <param name="length">How many.</param>
	/// <returns>The selection.</returns>
	public (int Start, int Length) Whole(int start, int length)
	{
		if (length <= 0)
		{
			return (start, 0);
		}

		int end = start + length;

		foreach ((int from, int count) in this.Placeholders())
		{
			if (from < end && from + count > start)
			{
				start = Math.Min(start, from);
				end = Math.Max(end, from + count);
			}
		}

		return (start, end - start);
	}

	/// <summary>
	/// Gets whether another text has the same characters in the same styles.
	/// </summary>
	/// <param name="other">The other.</param>
	/// <returns>Whether it has.</returns>
	public bool IsSameAs(TypedText other)
	{
		ArgumentNullException.ThrowIfNull(other);

		return this.Text == other.Text && this.styles.SequenceEqual(other.styles) && (this.Text.Length > 0 || Equals(this.EmptyStyle, other.EmptyStyle));
	}
}
