using System.Globalization;
using System.Text;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Models;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// The properties panel's editors, one for each kind of value (ADR 0081, VD-8 step 2): what's refused as it's typed,
/// steps undone as one, edges the same or each its own, colours, the model's paths, and formats by example.
/// </summary>
public sealed class PropertyEditorsTests : IDisposable
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>The culture to put back.</summary>
	private readonly CultureInfo culture = CultureInfo.CurrentCulture;

	/// <summary>
	/// Initialises a new instance of the <see cref="PropertyEditorsTests"/> class, with numbers written with a point.
	/// </summary>
	public PropertyEditorsTests()
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		CultureInfo.CurrentCulture = this.culture;
	}

	[Fact]
	public void GivenANumberOutsideItsLimitsWhenTypedThenItSaysSoAtOnceIsntAppliedAndGoesBack()
	{
		// Arrange
		DocumentDesignerViewModel designer = PropertyEditorsTests.Choose(SampleDocuments.Containers(), PropertyEditorsTests.Content.Child(0));
		NumberPropertyEditorViewModel lines = PropertyEditorsTests.Editor<NumberPropertyEditorViewModel>(designer, DesignerStrings.PropertyMaxLines);
		DesignDocument before = designer.Document;

		// Act
		lines.Text = "0";
		string? typed = lines.Error;
		lines.Commit();
		DesignDocument after = designer.Document;
		bool canRevert = lines.CanRevert;
		lines.Revert();

		// Assert
		Assert.NotNull(typed);
		Assert.Same(before, after);
		Assert.True(canRevert);
		Assert.Equal(string.Empty, lines.Text);
		Assert.Null(lines.Error);
		Assert.False(lines.CanRevert);
	}

	[Fact]
	public void GivenANumbersKeyHeldWhenItStepsThenTheEditorStaysAndOneUndoTakesAllItsStepsBack()
	{
		// Arrange
		DocumentDesignerViewModel designer = PropertyEditorsTests.Choose(SampleDocuments.Containers(), PropertyEditorsTests.Content.Child(0));
		DesignDocument before = designer.Document;
		EdgesPropertyEditorViewModel padding = PropertyEditorsTests.Editor<EdgesPropertyEditorViewModel>(designer, DesignerStrings.PropertyPadding);

		// Act: three steps, the first of which puts a padding around the text, so its place changes
		designer.StartStepping();
		padding.All.Step(up: true, fine: false);
		padding.All.Step(up: true, fine: false);
		padding.All.Step(up: true, fine: true);
		designer.EndStepping();
		string stepped = padding.All.Text;
		EdgesPropertyEditorViewModel now = PropertyEditorsTests.Editor<EdgesPropertyEditorViewModel>(designer, DesignerStrings.PropertyPadding);
		designer.UndoCommand.Execute(null);

		// Assert
		Assert.Equal("1.1", stepped);
		Assert.Same(padding, now);
		Assert.Same(before, designer.Document);
		Assert.Equal(string.Empty, padding.All.Text);
		Assert.False(designer.UndoCommand.CanExecute(null));
	}

	[Fact]
	public void GivenSidesOfTheirOwnWhenOneChangesThenTheOthersKeepTheirsAndSameMakesThemTheLeftOne()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		document = document with { Page = document.Page.WithMargins(PropertyValues.ParseEdges("10")) };
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document, TimeSpan.FromHours(1));
		EdgesPropertyEditorViewModel margins = PropertyEditorsTests.Editor<EdgesPropertyEditorViewModel>(designer, DesignerStrings.PropertyMargins);
		bool same = margins.IsSame;

		// Act
		margins.IsSame = false;
		margins.Sides[1].Text = "25";
		margins.Sides[1].Commit();
		string own = PropertyValues.FormatEdges(designer.Document.Page.Margins);
		bool stillOwn = !margins.IsSame;
		margins.IsSame = true;

		// Assert
		Assert.True(same);
		Assert.Equal(PropertyValues.ParseEdges("10 25 10 10"), PropertyValues.ParseEdges(own));
		Assert.True(stillOwn);
		Assert.Equal(PropertyValues.ParseEdges("10"), designer.Document.Page.Margins);
		Assert.True(margins.IsSame);
	}

	[Fact]
	public void GivenASideThatIsntALengthWhenTypedThenTheReasonNamesTheSide()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		EdgesPropertyEditorViewModel margins = PropertyEditorsTests.Editor<EdgesPropertyEditorViewModel>(designer, DesignerStrings.PropertyMargins);
		DesignDocument before = designer.Document;

		// Act
		margins.IsSame = false;
		margins.Sides[2].Text = "-1";
		margins.Sides[2].Commit();
		string? why = margins.Error;
		margins.Sides[2].Revert();

		// Assert
		Assert.StartsWith(DesignerStrings.SideRight, why, StringComparison.Ordinal);
		Assert.Same(before, designer.Document);
		Assert.Null(margins.Error);
	}

	[Fact]
	public void GivenMarginsWithNoRoomLeftWhenTypedThenTheyreRefusedAndThePagesAreLeftAsTheyWere()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		EdgesPropertyEditorViewModel margins = PropertyEditorsTests.Editor<EdgesPropertyEditorViewModel>(designer, DesignerStrings.PropertyMargins);
		DesignDocument before = designer.Document;

		// Act: an A4 page with 104 mm on each side has 2 mm left, too little for the barcode's 40 mm
		margins.IsSame = true;
		before = designer.Document;
		margins.All.Text = "104";
		margins.All.Commit();

		// Assert
		Assert.NotNull(margins.Error);
		Assert.Same(before, designer.Document);
	}

	[Fact]
	public void GivenAColourWhenPickedThenItsUsedOnceCommittedAndOfferedAgain()
	{
		// Arrange
		DocumentDesignerViewModel designer = PropertyEditorsTests.Choose(SampleDocuments.Containers(), PropertyEditorsTests.Content.Child(0));
		ColorPropertyEditorViewModel background = PropertyEditorsTests.Editor<ColorPropertyEditorViewModel>(designer, DesignerStrings.PropertyBackground);
		DesignDocument before = designer.Document;
		bool none = background.HasNoColor;

		// Act: two colours tried, then the second used
		background.Picked = Avalonia.Media.Color.FromRgb(1, 2, 3);
		background.Picked = Avalonia.Media.Color.FromRgb(0x1F, 0x4E, 0x79);
		DesignDocument trying = designer.Document;
		background.Commit();
		string used = background.Text;
		string[] recent = background.Recent.Select(color => color.Hex).ToArray();
		background.Use(string.Empty);

		// Assert
		Assert.True(none);
		Assert.Same(before, trying);
		Assert.Equal("#1F4E79", used);
		Assert.Equal("#1F4E79", recent[0]);
		Assert.DoesNotContain("#010203", recent);
		Assert.True(background.HasNoColor);
		Assert.IsType<TextElement>(designer.Document.Get(PropertyEditorsTests.Content.Child(0)));
	}

	[Fact]
	public void GivenAModelWhenAPathIsOfferedThenOnlyWhatFitsIsAndOneNotInItIsKeptAndSaysSo()
	{
		// Arrange
		DocumentDesignerViewModel designer = PropertyEditorsTests.Choose(SampleDocuments.Containers(), PropertyEditorsTests.Content.Child(0));
		designer.OpenModelDescription(PropertyEditorsTests.Stream(ModelSamples.Order), "shop.lpdm");
		PathPropertyEditorViewModel repeat = PropertyEditorsTests.Editor<PathPropertyEditorViewModel>(designer, DesignerStrings.PropertyRepeat);
		PathPropertyEditorViewModel when = PropertyEditorsTests.Editor<PathPropertyEditorViewModel>(designer, DesignerStrings.PropertyWhen);

		// Act
		string[] collections = repeat.Options.Select(option => option.Text).ToArray();
		string[] values = when.Options.Select(option => option.Text).ToArray();
		repeat.Text = "Lines";
		repeat.Commit();
		string[] inside = when.Options.Select(option => option.Text).ToArray();
		when.Text = "IsPaid";
		when.Commit();

		// Assert: values from the root, then those of the repeat's items first
		Assert.Equal(["Lines"], collections);
		Assert.Equal(["Number", "Name", "Date", "Customer.Name"], values);
		Assert.Equal(["Description", "Quantity"], inside[..2]);
		Assert.Contains(PlaceholderPath.Root + "Number", inside);
		Assert.Null(repeat.Warning);
		Assert.Equal("IsPaid", designer.Document.Get(PropertyEditorsTests.Content.Child(0)).When);
		Assert.Equal(DesignerStrings.PathNotInModel, when.Warning);
	}

	[Fact]
	public void GivenAPlaceholderForADateWhenItsFormatIsChosenThenItShowsTheSampleDataInTheDocumentsCulture()
	{
		// Arrange
		TextElement text = new TextElement { Runs = [new PlainTextRun { Text = "Date: " }, new PlaceholderRun { Placeholder = Placeholder.For("Date") }] };
		DesignDocument document = SampleDocuments.Containers().With(PropertyEditorsTests.Content.Child(0), text);
		DocumentDesignerViewModel designer = PropertyEditorsTests.Choose(document, PropertyEditorsTests.Content.Child(0));
		designer.OpenModelDescription(PropertyEditorsTests.Stream(ModelSamples.Order), "shop.lpdm");
		designer.OpenSampleData(PropertyEditorsTests.Stream("""{"Date":"2025-03-14"}"""), "order.json");
		FormatPropertyEditorViewModel format = PropertyEditorsTests.Editor<FormatPropertyEditorViewModel>(designer, DesignerStrings.FormatPropertyFormatOf("Date"));

		// Act
		int day = format.Choices.ToList().FindIndex(choice => choice.Format == "d MMM yyyy");
		string shown = format.Choices[day].Description;
		format.SelectedIndex = day;
		string? chosen = PropertyEditorsTests.FormatOf(designer);
		format.SelectedIndex = format.Choices.Count - 1;
		bool own = format.IsOwn;
		format.Text = "yyyy";
		string? example = format.Example;
		format.Commit();

		// Assert
		Assert.True(format.IsShown);
		Assert.Contains(new DateTime(2025, 3, 14).ToString("d MMM yyyy", designer.Document.Culture), shown, StringComparison.Ordinal);
		Assert.Equal("d MMM yyyy", chosen);
		Assert.True(own);
		Assert.Contains("2025", example, StringComparison.Ordinal);
		Assert.Equal("yyyy", PropertyEditorsTests.FormatOf(designer));
	}

	[Fact]
	public void GivenAPlaceholderForTextWhenShownThenItHasNoFormatToChoose()
	{
		// Arrange
		DocumentDesignerViewModel designer = PropertyEditorsTests.Choose(SampleDocuments.Containers(), PropertyEditorsTests.Content.Child(0));

		// Act
		designer.OpenModelDescription(PropertyEditorsTests.Stream(ModelSamples.Order), "shop.lpdm");

		// Assert
		Assert.False(PropertyEditorsTests.Editor<FormatPropertyEditorViewModel>(designer, DesignerStrings.FormatPropertyFormatOf("Name")).IsShown);
	}

	[Fact]
	public void GivenATextsPlaceholderWhenItsTypedAwayThenItsFormatGoesAndTheTextsEditorStays()
	{
		// Arrange
		DocumentDesignerViewModel designer = PropertyEditorsTests.Choose(SampleDocuments.Containers(), PropertyEditorsTests.Content.Child(0));
		TextPropertyEditorViewModel text = PropertyEditorsTests.Editor<TextPropertyEditorViewModel>(designer, DesignerStrings.PropertyText);

		// Act
		text.Text = "{{Total}} and {{Date}}";
		text.Commit();

		// Assert
		Assert.Same(text, PropertyEditorsTests.Editor<TextPropertyEditorViewModel>(designer, DesignerStrings.PropertyText));
		Assert.Equal(
			[DesignerStrings.FormatPropertyFormatOf("Total"), DesignerStrings.FormatPropertyFormatOf("Date")],
			designer.PropertyGroups.SelectMany(group => group.Editors).OfType<FormatPropertyEditorViewModel>().Select(editor => editor.Name));
	}

	[Fact]
	public void GivenAnElementsFontWhenShownThenTheFamiliesAreListedAsFonts()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));

		// Act
		FontPropertyEditorViewModel font = designer.PropertyGroups.SelectMany(group => group.Editors).OfType<FontPropertyEditorViewModel>().First();

		// Assert
		Assert.Equal(font.Choices, font.Fonts.Select(family => family.Name));
		Assert.Equal(5, font.Fonts.Count);
		Assert.Equal(2, font.Fonts.Count(family => family.Signs is not null));
	}

	[Fact]
	public void GivenSampleDataWithADateWhenTypedThenItsADateToFormat()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		designer.OpenModelDescription(PropertyEditorsTests.Stream(ModelSamples.Order), "shop.lpdm");
		designer.OpenSampleData(PropertyEditorsTests.Stream("""{"Date":"2025-03-14T10:00:00+05:00","Lines":[{"Quantity":2}]}"""), "order.json");

		// Act
		IReadOnlyDictionary<string, object?> data = SampleData.Typed(designer.Model);

		// Assert: as written, whatever this computer's time zone
		Assert.Equal(new DateTime(2025, 3, 14, 10, 0, 0), data["Date"]);
		Assert.Single(Assert.IsType<object[]>(data["Lines"]));
	}

	/// <summary>
	/// Shows a document in a designer, with an element chosen.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>The designer.</returns>
	private static DocumentDesignerViewModel Choose(DesignDocument document, ElementPath path)
	{
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document, TimeSpan.FromHours(1));
		designer.Choose(path);

		return designer;
	}

	/// <summary>
	/// Finds an editor in the panel.
	/// </summary>
	/// <typeparam name="T">Its kind.</typeparam>
	/// <param name="designer">The designer.</param>
	/// <param name="name">The property's name.</param>
	/// <returns>The editor.</returns>
	private static T Editor<T>(DocumentDesignerViewModel designer, string name)
		where T : PropertyEditorViewModel
	{
		return Assert.IsType<T>(designer.PropertyGroups.SelectMany(group => group.Editors).Single(editor => editor.Name == name));
	}

	/// <summary>
	/// Gets the format of the first text's placeholder.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <returns>The format, or <see langword="null"/>.</returns>
	private static string? FormatOf(DocumentDesignerViewModel designer)
	{
		return ((TextElement)designer.Document.Get(PropertyEditorsTests.Content.Child(0))).Runs.OfType<PlaceholderRun>().Single().Placeholder.Format;
	}

	/// <summary>
	/// Makes a stream of text.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The stream.</returns>
	private static MemoryStream Stream(string text)
	{
		return new MemoryStream(Encoding.UTF8.GetBytes(text));
	}
}
