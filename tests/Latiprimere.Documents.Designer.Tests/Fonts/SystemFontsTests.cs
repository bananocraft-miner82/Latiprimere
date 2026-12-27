using Latiprimere.Documents.Designer.Fonts;
using Latiprimere.Documents.Designer.Tests.Builders;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Fonts;

/// <summary>
/// The computer's fonts, found in its font folders and grouped into families (ADR 0089, D10).
/// </summary>
public sealed class SystemFontsTests
{
	[Fact]
	public void GivenAFolderOfFontsWhenSearchedThenTheirFacesAreGroupedIntoFamiliesAndWhatIsntOneIsLeftOut()
	{
		// Arrange — a folder within a folder, a file that isn't a font, one of another kind, and a restricted font
		string folder = Directory.CreateTempSubdirectory("latiprimere-fonts-").FullName;

		try
		{
			string inner = Directory.CreateDirectory(Path.Combine(folder, "inner")).FullName;
			File.Copy(TestFontFiles.Regular, Path.Combine(folder, "NotoSans-Regular.TTF"));
			File.Copy(TestFontFiles.Bold, Path.Combine(inner, "NotoSans-Bold.ttf"));
			File.Copy(TestFontFiles.Chinese, Path.Combine(inner, "NotoSansSC.otf"));
			File.WriteAllBytes(Path.Combine(folder, "broken.ttf"), [1, 2, 3, 4]);
			File.Copy(TestFontFiles.Regular, Path.Combine(folder, "notes.txt"));
			string other = Directory.CreateDirectory(Path.Combine(folder, "other")).FullName;
			File.WriteAllBytes(Path.Combine(other, "Restricted.ttf"), TestFontFiles.RestrictedRegular());

			// Act
			IReadOnlyList<FoundFamily> families = SystemFonts.Find([folder, folder, Path.Combine(folder, "missing")]);

			// Assert — the restricted copy is a Noto Sans too, listed with why it can't be embedded
			FoundFamily noto = Assert.Single(families, family => family.Name == "Noto Sans");
			Assert.Equal(3, noto.Faces.Count);
			Assert.Single(families, family => family.Name == "Noto Sans SC");
			Assert.Equal(2, families.Count);
			Assert.Single(noto.Faces, face => face.Refusal is not null && face.Path.EndsWith("Restricted.ttf", StringComparison.Ordinal));
			Assert.Single(noto.Faces, face => face.IsBold && face.Weight == 700);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	[Fact]
	public void GivenAFamilyFoundWhenLoadedThenItsFacesAreTheStylesTheirTablesSay()
	{
		// Act
		FontFamily family = TestFontFiles.NotoSans().Load();

		// Assert — no italic, so it's made
		Assert.Equal("Noto Sans", family.Name);
		Assert.Equal(FontFace.FromFile(TestFontFiles.Regular), family.Regular);
		Assert.Equal(FontFace.FromFile(TestFontFiles.Bold), family.Bold);
		Assert.Null(family.Italic);
		Assert.Null(family.BoldItalic);
	}

	[Fact]
	public void GivenAFamilyWhoseRegularFaceIsRestrictedWhenAskedThenItSaysWhyAndABoldOneIsLeftToBeMade()
	{
		// Arrange
		FoundFace restricted = new FoundFace(TestFontFiles.Regular, 0, "Noto Sans", false, false, 400, "restricted");
		FoundFace restrictedBold = new FoundFace(TestFontFiles.Bold, 0, "Noto Sans", true, false, 700, "restricted");
		FoundFace regular = new FoundFace(TestFontFiles.Regular, 0, "Noto Sans", false, false, 400, null);

		// Act
		FoundFamily forbidden = new FoundFamily("Noto Sans", [restricted]);
		FontFamily allowed = new FoundFamily("Noto Sans", [regular, restrictedBold]).Load();

		// Assert
		Assert.Equal("restricted", forbidden.Refusal);
		Assert.Null(allowed.Bold);
	}

	[Fact]
	public void GivenFacesOfManyWeightsWhenAFamilyTakesItsFourThenEachIsTheNearestToItsStyle()
	{
		// Arrange — a light and a regular face, a semibold and a bold; and a family of only a bold face
		FontFamily family = new FoundFamily("Noto Sans",
		[
			new FoundFace(TestFontFiles.Bold, 0, "Noto Sans", false, false, 300, null),
			new FoundFace(TestFontFiles.Regular, 0, "Noto Sans", false, false, 400, null),
			new FoundFace(TestFontFiles.Regular, 0, "Noto Sans", true, false, 600, null),
			new FoundFace(TestFontFiles.Bold, 0, "Noto Sans", true, false, 700, null)
		]).Load();
		FontFamily onlyBold = new FoundFamily("Noto Sans", [new FoundFace(TestFontFiles.Bold, 0, "Noto Sans", true, false, 700, null)]).Load();

		// Assert
		Assert.Equal(FontFace.FromFile(TestFontFiles.Regular), family.Regular);
		Assert.Equal(FontFace.FromFile(TestFontFiles.Bold), family.Bold);
		Assert.Equal(FontFace.FromFile(TestFontFiles.Bold), onlyBold.Regular);
	}

	[Fact]
	public void GivenThisSystemWhenItsFoldersAreSearchedThenEachFamilyHasANameAndAFace()
	{
		// Act
		IReadOnlyList<string> folders = SystemFonts.Folders();
		IReadOnlyList<FoundFamily> families = SystemFonts.Find(folders);

		// Assert — what's installed differs, so only its shape is checked
		Assert.NotEmpty(folders);
		Assert.All(families, family => Assert.False(string.IsNullOrWhiteSpace(family.Name)));
		Assert.All(families, family => Assert.NotEmpty(family.Faces));
		Assert.DoesNotContain(families, family => family.Name.Equals("Helvetica", StringComparison.OrdinalIgnoreCase));
	}
}
