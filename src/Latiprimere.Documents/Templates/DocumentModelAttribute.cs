namespace Latiprimere.Documents.Templates;

/// <summary>
/// Names a model type for a <see cref="DocumentModelContext"/> to describe, so templates can be bound to it (ADR 0079,
/// T4). Put it on a partial class deriving from <see cref="DocumentModelContext"/>, once for each model; the source
/// generator in this package writes, at compile time and without reflection, a <see cref="DocumentModelType{T}"/>
/// property for the model and for every type reachable from it, named after each type, and a <c>Default</c> instance.
/// </summary>
/// <remarks>
/// <para>
/// Each public property a template can use is described: values (text, numbers, dates, enumerations and anything
/// else formattable, and types from <c>System</c> and <c>Microsoft</c> namespaces, printed as text), objects (their own
/// properties reached along a path), collections of objects (repeated over), and images (a <c>byte[]</c>,
/// <see cref="ReadOnlyMemory{T}"/> or <see cref="Memory{T}"/> of bytes, or a <see cref="Stream"/>). The model's types
/// needn't be partial or in the same assembly.
/// </para>
/// <para>
/// <c>.lpdt</c> files added to the project as <c>AdditionalFiles</c> are checked against the models the project
/// describes, so a misspelt placeholder is a build warning.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// [DocumentModel(typeof(Order))]
/// internal sealed partial class OrderModels : DocumentModelContext;
///
/// DocumentTemplate&lt;Order&gt; template = DocumentTemplate.Load(stream, OrderModels.Default.Order);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DocumentModelAttribute : Attribute
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentModelAttribute"/> class.
	/// </summary>
	/// <param name="type">The model's type.</param>
	public DocumentModelAttribute(Type type)
	{
		this.Type = type;
	}

	/// <summary>
	/// Gets the model's type.
	/// </summary>
	public Type Type { get; }
}
