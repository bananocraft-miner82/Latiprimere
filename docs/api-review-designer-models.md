# API review of the designer's models

> Status: **Decided and applied** (2026-12-12): all six as recommended, except that decision 6's additions are made now rather than after 1.0 (owner: "Accept all, but we can look at the additions now rather than after 1.0"). Recorded in [ADR 0082](decisions/0082-api-review-designer-models.md). Part of VD-4 of the visual designer ([ADR 0081](decisions/0081-visual-document-designer.md), D9 and D11), which asks for this review of `DocumentTemplate.WithModelName` and the generator's model description. It also covers the designer control's three new methods.

## Why now

Everything here is in `PublicAPI.Unshipped.txt`, or is a file format and MSBuild properties that no release has shipped. It can all still change freely. After 1.0, a rename waits for a major version ([ADR 0044](decisions/0044-room-to-grow-after-1-0.md)), and a file format, once people have files in it, can only grow.

## What it adds

| Addition | Where | What it is |
|---|---|---|
| `DocumentTemplate.WithModelName(string?)` | `Latiprimere.Documents` | The template naming another model, or none; always untyped. A blank name throws `ArgumentException` |
| `LatiprimereWriteDocumentModels` | MSBuild, `Latiprimere.Documents.targets` | `true` makes the source generator describe each `DocumentModelContext` |
| `LatiprimereDocumentModelsPath` | MSBuild | Where the descriptions go; the output folder by default |
| `<Context's full name>.lpdm` | A file | The description: JSON, format version 1, with the schema `docs/schemas/document-model-1.json` |
| `DocumentModelProperty.ValueType` | `Latiprimere.Documents` | A value's type, `Type?`, set with `init`; added by decision 6 |
| `DocumentModelProperty.Summary` | `Latiprimere.Documents` | What the property is, for people, `string?`, set with `init`; added by decision 6 |
| `DocumentModelDescription` | `Latiprimere.Documents` | Reads an `.lpdm`: `Read(stream)`, `Context`, `Models`, `Find(name)`, `FormatVersion` and `FileExtension`; added by decision 6 |
| `DocumentDesigner.UseModel(DocumentModelType)` | `Latiprimere.Documents.Designer` | Designs for an application's own model |
| `DocumentDesigner.OpenModelDescription(Stream, string? fileName = null)` | `Latiprimere.Documents.Designer` | Designs for the model an `.lpdm` describes |
| `DocumentDesigner.OpenSampleData(Stream, string? fileName = null)` | `Latiprimere.Documents.Designer` | Shows the pages filled with a JSON object's data |

The description looks like this, on one line:

```json
{"formatVersion":1,"context":"Shop.OrderModels","models":["Order"],"types":[
  {"name":"Order","properties":[
    {"name":"Number","kind":"value","value":"text"},
    {"name":"Date","kind":"value","value":"date"},
    {"name":"Lines","kind":"collection","type":"OrderLine"},
    {"name":"Logo","kind":"image"}]},
  {"name":"OrderLine","properties":[{"name":"Quantity","kind":"value","value":"number"}]}]}
```

## Overall

The shape holds. There's one new member in `Latiprimere.Documents`, and it follows `WithCulture`. The description follows the template file's rules: a format version, a published schema, unknown names refused, and limits on size, depth and counts ([ADR 0079](decisions/0079-document-templates.md), T2). The control's methods follow `Open`. As proposed, the description's reader was internal to the designer; decision 6 made it public, as `DocumentModelDescription`.

Checked and fine as they are:

- **`WithModelName(null)`** gives a template that names no model, as `DocumentTemplate.Create` without a model does.
- **The reader refuses** a file over 4 MiB, nested deeper than 8, with more than 4,096 types or 4,096 properties in a type, or with a name over 1,024 characters. It also refuses a version other than 1, an unknown name at any level, a type named twice, a type that's missing, and a property named twice. Errors are `InvalidDataException`, as for a template that can't be read.
- **Sample data** has a limit of 16 MiB and a depth of 64. `DocumentModel.FromJson` reads it, as it reads an application's own data.
- **The generator writes nothing** unless asked, and nothing for a context it reports an error on.

## Decisions for the owner

| # | Question | Recommendation | Breaking? |
|---|---|---|---|
| 1 | The new names | Keep them all | No |
| 2 | `WithModelName` on a typed template | Keep it untyped | No |
| 3 | How the description gets to disk | Keep the generated file and the copy, and say so | No |
| 4 | The `value` sort in the description | Keep it, in the description only | No |
| 5 | Optional `fileName` on the control | Keep the optional parameter | No |
| 6 | Additions that can wait | After 1.0, as additions; **decided: made now** | No |

### 1. The new names

- **`WithModelName`,** as `WithCulture` is. Both give a copy with one thing changed.
- **`LatiprimereWriteDocumentModels`,** as `LatiprimereLicense` names a Latiprimere property: the product's prefix, then what it does.
- **`LatiprimereDocumentModelsPath`,** a folder, as .NET's own `…Path` properties such as `CompilerGeneratedFilesOutputPath` are.
- **`.lpdm`,** for Latiprimere document model, beside `.lpdt` for Latiprimere document template.
- **`UseModel`, `OpenModelDescription` and `OpenSampleData`.** `Open` is for files, as `Open(template)` is; `UseModel` is for an object the application already has.

**Recommendation:** keep them all.

### 2. `WithModelName` on a typed template

**Today** `WithModelName` is on `DocumentTemplate`, and gives an untyped `DocumentTemplate` even when it's called on a `DocumentTemplate<TModel>`. A typed template's model name comes from its type, so naming another model can't keep the type.

**Recommendation:** keep it untyped. Its remarks say so. The designer works untyped, and the template it saves is loaded with `Load(stream, model)`, which checks the name.

**Alternative:** have `DocumentTemplate<TModel>` hide it with `new` and throw. That's more surprising than a result that is plainly untyped.

### 3. How the description gets to disk

**Today** a source generator can't write files. So the generator puts the JSON in a comment in a generated file, `<context>.lpdm.g.cs`. When the property is set, the build targets turn on `EmitCompilerGeneratedFiles` and, after compiling, copy that one line out to `<context>.lpdm`. A side effect is that the compiler also writes the project's other generated files under `obj`, as it does whenever a project turns that on.

**Recommendation:** keep it, and say in the guide (VD-6) that the option writes the generated files under `obj`, as `EmitCompilerGeneratedFiles` does. It works in every build, including `dotnet build` and Visual Studio, without a task assembly in the package. Verified on `samples/Latiprimere.Examples`.

**Alternative:** an MSBuild task that loads the project's assembly and describes its contexts by reflection. That needs a task assembly built for both the .NET and the .NET Framework MSBuild, and loading the application's own code at build time, which is what the generator was chosen to avoid ([ADR 0079](decisions/0079-document-templates.md), T4).

### 4. The `value` sort in the description

**Today** a value's property says what sort of value it holds: `text`, `number`, `date`, `time` or `boolean`. The designer uses it to offer formats and to make up sample values. `DocumentModelProperty` has no such member, so a model the designer is given as a `DocumentModelType`, through `UseModel`, has all its values taken as text.

**Recommendation:** keep it, in the description only. It's optional in the schema, and the reader takes a missing one as `text`. Nothing at run time needs it: the filler formats whatever value it's given. (Decision 6 then added `DocumentModelProperty.ValueType`, so a hosted model has sorts too.)

**Alternative:** add `DocumentModelProperty.ValueType`, so `UseModel` knows the sorts too. That's a public addition to `Latiprimere.Documents` for the designer's sake only. It can come later as an addition (decision 6).

### 5. Optional `fileName` on the control

**Today** `OpenModelDescription` and `OpenSampleData` take `string? fileName = null`. The panel shows the name, and a stream has none.

**Recommendation:** keep the optional parameter. The package is new, and a later parameter would come in a new overload with no optional parameters, as the public API analyzer requires (RS0026).

**Alternative:** two overloads each, with and without the name.

### 6. Additions that can wait

Recommended after 1.0, as additive changes. **Decided: made now,** in this shape:

- **`DocumentModelProperty.ValueType`** (`Type?`, `init`), so a hosted model's values have sorts (decision 4). The generator sets it for every value whose type the context can name with `typeof`, such as `typeof(global::System.DateOnly?)`. Setting it on a property that isn't a value throws `ArgumentException`. The designer takes a value's sort from it, for a hosted model and a description alike. Filling a template doesn't use it.
- **`DocumentModelProperty.Summary`** (`string?`, `init`): the property's documentation. The generator writes each property's `<summary>` as plain text into the description, as `summary`, at most 1,000 characters. References become their names, such as `<see cref="Order"/>` as `Order`. This needs a project that parses documentation comments, as `GenerateDocumentationFile` does. The summaries go in the `.lpdm` only, not in the generated code, so an application carries no documentation text at run time. The designer shows a summary as the property's tooltip. The schema allows up to 4,096 characters, for descriptions written by other tools.
- **`DocumentModelDescription`,** the reader, moved from the designer into `Latiprimere.Documents.Templates`:
  - `static DocumentModelDescription Read(Stream stream)` throws `InvalidDataException`, with the same limits as before;
  - `string? Context` and `IReadOnlyList<DocumentModelType> Models` give what the file holds;
  - `DocumentModelType? Find(string name)` finds a model by name;
  - `const int FormatVersion = 1` and `const string FileExtension = ".lpdm"` match `DocumentTemplate`'s.

  The types it reads describe a shape only: `GetValue` gives `null`, and a value's `ValueType` stands for its sort (`string`, `decimal`, `DateTime`, `TimeSpan` or `bool`). `InvalidDataException` is used rather than `DocumentTemplateException`, because the file isn't a template and has no paths to report.
