using System;
using System.IO;
using System.Text;
using Latiprimere.Documents;
using Xunit;

namespace LatiprimereExamples.Tests;

/// <summary>
/// The thank-you note of "Making documents": Greek and Cyrillic in Noto Sans, and Chinese in Noto Sans SC, which it
/// falls back to, each embedded.
/// </summary>
public sealed class ThankYouNoteTests
{
	[Fact]
	public void GivenTheSamplesFontsWhenTheNoteIsMadeThenItIsOnePageWithBothFontsEmbedded()
	{
		// Arrange
		FontFamily notoSans = MakingDocuments.NotoSans(Path.Combine(AppContext.BaseDirectory, "Fonts"));

		// Act
		Document note = MakingDocuments.ThankYouNote(notoSans, MakingDocuments.SampleOrder);
		string pdf = Encoding.Latin1.GetString(note.ToPdf());

		// Assert
		Assert.Equal(1, note.CountPages());
		Assert.Contains("/FontFile2", pdf, StringComparison.Ordinal);
		Assert.Contains("/FontFile3", pdf, StringComparison.Ordinal);
		Assert.Contains("NotoSans-Regular", pdf, StringComparison.Ordinal);
		Assert.Contains("NotoSans-Bold", pdf, StringComparison.Ordinal);
		Assert.Contains("NotoSansSC-Regular", pdf, StringComparison.Ordinal);
	}
}
