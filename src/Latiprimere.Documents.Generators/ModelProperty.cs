namespace Latiprimere.Documents.Generators;

/// <summary>
/// A model's property, as the generated code describes it.
/// </summary>
/// <param name="Name">Its name in paths.</param>
/// <param name="Kind">What it holds: <see cref="ModelKinds"/>.</param>
/// <param name="ElementKey">For an object, its type's key; for a collection, its items' type's key; otherwise
/// <see langword="null"/>.</param>
/// <param name="Access">The expression reading it from <c>value</c>.</param>
internal sealed record ModelProperty(string Name, int Kind, string? ElementKey, string Access);
