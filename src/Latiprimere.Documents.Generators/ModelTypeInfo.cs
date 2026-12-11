namespace Latiprimere.Documents.Generators;

/// <summary>
/// A model type, as the generated code describes it.
/// </summary>
/// <param name="Key">Its fully qualified name in C#, which identifies it.</param>
/// <param name="Name">Its model name, which a template's manifest gives: its name, with its containing types' and
/// its type arguments'.</param>
/// <param name="MemberName">The context's property for it.</param>
/// <param name="Properties">The properties templates can use.</param>
internal sealed record ModelTypeInfo(string Key, string Name, string MemberName, EquatableArray<ModelProperty> Properties);
