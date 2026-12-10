# Latiprimere.Documents' build targets

`Latiprimere.Documents.targets` is packed as both `build/` and `buildTransitive/`, so a project referencing the package,
directly or through another, has its `.lpdt` templates checked when it builds (ADR 0079, T4).
