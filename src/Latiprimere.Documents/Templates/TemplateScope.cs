namespace Latiprimere.Documents.Templates;

/// <summary>
/// Where a template's paths start as it is filled: the model, and inside a repeated element the item and its number.
/// </summary>
/// <param name="Root">The model.</param>
/// <param name="Item">The item, or the model outside repetition; <see langword="null"/> for a null item.</param>
/// <param name="Index">The item's number, from 1, or <see langword="null"/> outside repetition.</param>
internal sealed record TemplateScope(ModelNode Root, ModelNode? Item, int? Index);
