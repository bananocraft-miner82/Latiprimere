using System.Text.Json;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// The model a template is designed for: its properties, which the model panel offers as placeholders, and the data
/// the filled view shows (ADR 0081, D9 and D10). Immutable.
/// </summary>
internal sealed class DesignModel
{
	/// <summary>The data the filled view shows, made once it's needed.</summary>
	private readonly Lazy<JsonElement> data;

	/// <summary>
	/// Initialises a new instance of the <see cref="DesignModel"/> class.
	/// </summary>
	/// <param name="source">Where it came from.</param>
	/// <param name="sourceName">The file it came from, or <see langword="null"/>.</param>
	/// <param name="models">The models it offers: one, or each a description's context was given.</param>
	/// <param name="root">The one designed for, among them.</param>
	/// <param name="sample">Sample data to fill the template with, or <see langword="null"/> to make some up.</param>
	/// <param name="sampleName">The file the sample data came from, or <see langword="null"/>.</param>
	public DesignModel(ModelSource source, string? sourceName, IReadOnlyList<DocumentModelType> models, DocumentModelType root, JsonElement? sample, string? sampleName)
	{
		ArgumentNullException.ThrowIfNull(models);
		ArgumentNullException.ThrowIfNull(root);

		this.Source = source;
		this.SourceName = sourceName;
		this.Models = models;
		this.Root = root;
		this.Sample = sample;
		this.SampleName = sampleName;
		this.data = new Lazy<JsonElement>(() => sample is JsonElement given ? SampleData.Complete(this, given) : SampleData.Make(this));
	}

	/// <summary>Gets where it came from.</summary>
	public ModelSource Source { get; }

	/// <summary>Gets the file it came from, or <see langword="null"/>.</summary>
	public string? SourceName { get; }

	/// <summary>Gets the models it offers.</summary>
	public IReadOnlyList<DocumentModelType> Models { get; }

	/// <summary>Gets the model designed for.</summary>
	public DocumentModelType Root { get; }

	/// <summary>Gets the sample data given, or <see langword="null"/> when it's made up.</summary>
	public JsonElement? Sample { get; }

	/// <summary>Gets the file the sample data came from, or <see langword="null"/>.</summary>
	public string? SampleName { get; }

	/// <summary>
	/// Gets a value indicating whether a template saved for it names it, as a description or an application's
	/// model does, so loading the template with the model's type checks it (ADR 0081, D11). A model guessed from
	/// sample data or the template has no name to give.
	/// </summary>
	public bool NamesModel
	{
		get
		{
			return this.Source is ModelSource.Description or ModelSource.Type;
		}
	}

	/// <summary>
	/// Gets the data the filled view shows: the sample given, with values made up for what the model has and it
	/// doesn't, such as an image the template shows; or, with no sample, values made up from the model.
	/// </summary>
	public JsonElement Data
	{
		get
		{
			return this.data.Value;
		}
	}

	/// <summary>
	/// Makes a model of an application's model type.
	/// </summary>
	/// <param name="type">The type.</param>
	/// <returns>The model, whose values are all taken as text.</returns>
	public static DesignModel FromType(DocumentModelType type)
	{
		ArgumentNullException.ThrowIfNull(type);

		return new DesignModel(ModelSource.Type, null, [type], type, null, null);
	}

	/// <summary>
	/// Gives the model designing for another of its models.
	/// </summary>
	/// <param name="name">The model's name.</param>
	/// <returns>The model, or this one when it has none of that name.</returns>
	public DesignModel WithRoot(string? name)
	{
		DocumentModelType? root = this.Models.FirstOrDefault(model => model.Name == name);

		return root is null || ReferenceEquals(root, this.Root) ? this : new DesignModel(this.Source, this.SourceName, this.Models, root, this.Sample, this.SampleName);
	}

	/// <summary>
	/// Gives the model with sample data to fill the template with.
	/// </summary>
	/// <param name="sample">The data, a JSON object.</param>
	/// <param name="name">The file it came from, or <see langword="null"/>.</param>
	/// <returns>The model.</returns>
	public DesignModel WithSample(JsonElement sample, string? name)
	{
		return new DesignModel(this.Source, this.SourceName, this.Models, this.Root, sample.Clone(), name);
	}
}
