# 0082: Public API review of the designer's models

- Status: Accepted
- Date: 2026-12-12

## Context

VD-4 of the visual designer ([ADR 0081](0081-visual-document-designer.md), D9 and D11) adds:

- one member to `Latiprimere.Documents`, `DocumentTemplate.WithModelName`;
- a file the source generator writes, the `.lpdm` model description, with its schema and two MSBuild properties;
- three methods on the designer control.

None of it has shipped. It was reviewed in [api-review-designer-models.md](../api-review-designer-models.md). The shape held, and six questions were put to the owner.

## Decision

Owner decision, 2026-12-12: "Accept all, but we can look at the additions now rather than after 1.0." Each is decided as the review recommends, except decision 6, whose additions are made now:

1. **Names:** keep `WithModelName`, `LatiprimereWriteDocumentModels`, `LatiprimereDocumentModelsPath`, `.lpdm`, `UseModel`, `OpenModelDescription` and `OpenSampleData`.
2. **`WithModelName` gives an untyped template,** even on a typed one, since a typed template's model is its type's.
3. **The description gets to disk** through a comment in a generated file, which the build targets copy out. The option turns on `EmitCompilerGeneratedFiles`, and the guide (VD-6) says so.
4. **A value's sort** stays in the description, optional, and is read as text when it's missing.
5. **The control's `fileName`** stays an optional parameter.
6. **Made now, rather than after 1.0:**
   - `DocumentModelProperty.ValueType`, which the generator sets for values;
   - `DocumentModelProperty.Summary`, written into descriptions from documentation comments' summaries;
   - `DocumentModelDescription`, a public reader for `.lpdm` files, in `Latiprimere.Documents.Templates`.

## Consequences

- `Latiprimere.Documents` gains `WithModelName`, two `init` properties on `DocumentModelProperty`, and `DocumentModelDescription`. All are additive, and the existing constructor is unchanged.
- The generated code sets `ValueType` with `typeof`, where the context can name the type. Summaries go into the `.lpdm` only, so applications carry no documentation text at run time.
- The designer's description reader is a wrapper over `DocumentModelDescription`, and its messages moved into `Latiprimere.Documents`. The designer takes a value's sort from `ValueType`, so a hosted model's values get sorts too, and it shows summaries as tooltips.
- The schema, `docs/schemas/document-model-1.json`, gains `summary`, up to 4,096 characters. It is still format version 1, as nothing has shipped.
- The guide (VD-6) covers the MSBuild properties, `EmitCompilerGeneratedFiles`, and documentation comments for summaries.
