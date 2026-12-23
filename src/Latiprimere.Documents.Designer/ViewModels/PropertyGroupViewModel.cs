using System.Collections.ObjectModel;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A heading in the properties panel, with the properties under it.
/// </summary>
/// <param name="Name">The heading.</param>
/// <param name="Editors">The properties under it.</param>
internal sealed record PropertyGroupViewModel(string Name, ObservableCollection<PropertyEditorViewModel> Editors);
