using Latiprimere.Designer.Resources;
using Latiprimere.Documents;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Designer.Starters;

/// <summary>
/// What a new document starts from (ADR 0081, VD-8 step 5): a blank page, or an example template with its model's
/// description, sample data and a picture, which the app carries. <c>samples/Latiprimere.Examples</c> makes them.
/// </summary>
internal sealed class Starter
{
	/// <summary>The files' name, without an extension, or <see langword="null"/> for the blank page.</summary>
	private readonly string? file;

	/// <summary>
	/// Initialises a new instance of the <see cref="Starter"/> class.
	/// </summary>
	/// <param name="file">The files' name, or <see langword="null"/> for the blank page.</param>
	/// <param name="name">What it's called.</param>
	/// <param name="description">What it is.</param>
	private Starter(string? file, string name, string description)
	{
		this.file = file;
		this.Name = name;
		this.Description = description;
	}

	/// <summary>Gets the blank page.</summary>
	public static Starter Blank { get; } = new Starter(null, AppStrings.StarterBlank, AppStrings.StarterBlankHint);

	/// <summary>Gets them all, the blank page first.</summary>
	public static IReadOnlyList<Starter> All { get; } =
	[
		Starter.Blank,
		new Starter("invoice", AppStrings.StarterInvoice, AppStrings.StarterInvoiceHint),
		new Starter("packing-slip", AppStrings.StarterPackingSlip, AppStrings.StarterPackingSlipHint),
		new Starter("shipping-label", AppStrings.StarterLabel, AppStrings.StarterLabelHint),
	];

	/// <summary>Gets what it's called.</summary>
	public string Name { get; }

	/// <summary>Gets what it is.</summary>
	public string Description { get; }

	/// <summary>Gets a value indicating whether it's an example, with a model and sample data.</summary>
	public bool IsExample
	{
		get
		{
			return this.file is not null;
		}
	}

	/// <summary>
	/// Opens it in the designer: an example filled with its data, or the blank page.
	/// </summary>
	/// <param name="designer">The designer.</param>
	public void OpenIn(IDesignerSurface designer)
	{
		ArgumentNullException.ThrowIfNull(designer);

		if (this.file is null)
		{
			designer.Open(DocumentTemplate.Create(PageSettings.For(MediaSize.A4), document => document.Content(content => { })));

			return;
		}

		using (Stream template = this.Read(DocumentTemplate.FileExtension))
		{
			designer.Open(DocumentTemplate.Load(template));
		}

		using (Stream model = this.Read(DocumentModelDescription.FileExtension))
		{
			designer.OpenModelDescription(model, this.file + DocumentModelDescription.FileExtension);
		}

		using Stream sample = this.Read(".json");
		designer.OpenSampleData(sample, this.file + ".json");
	}

	/// <summary>
	/// Opens the picture of an example's first page, filled.
	/// </summary>
	/// <returns>The PNG, or <see langword="null"/> for the blank page.</returns>
	public Stream? OpenPicture()
	{
		return this.file is null ? null : this.Read(".png");
	}

	/// <summary>
	/// Opens one of an example's files.
	/// </summary>
	/// <param name="extension">Which.</param>
	/// <returns>The file.</returns>
	private Stream Read(string extension)
	{
		string name = "Starters/" + this.file + extension;

		return typeof(Starter).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"The app was built without {name}.");
	}
}
