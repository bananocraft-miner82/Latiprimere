namespace Latiprimere.Documents.Generators;

/// <summary>
/// A model's property, as the generated code describes it.
/// </summary>
/// <param name="Name">Its name in paths.</param>
/// <param name="Kind">What it holds: <see cref="ModelKinds"/>.</param>
/// <param name="ElementKey">For an object, its type's key; for a collection, its items' type's key; otherwise
/// <see langword="null"/>.</param>
/// <param name="Access">The expression reading it from <c>value</c>.</param>
/// <param name="Value">For a value, what sort it is, as a model description names it: <c>text</c>, <c>number</c>,
/// <c>date</c>, <c>time</c> or <c>boolean</c>; otherwise <see langword="null"/>.</param>
/// <param name="ValueType">For a value, its type as <c>typeof</c> names it, for
/// <c>DocumentModelProperty.ValueType</c>; <see langword="null"/> otherwise, or if the context can't name it.</param>
/// <param name="Summary">The property's documentation, its <c>summary</c> as plain text, for a model description;
/// <see langword="null"/> if it has none, or the project doesn't parse documentation comments.</param>
internal sealed record ModelProperty(string Name, int Kind, string? ElementKey, string Access, string? Value, string? ValueType, string? Summary);
