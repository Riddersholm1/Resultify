## What this changes

<!-- The behaviour that differs, and why it should. -->

## Why

<!-- The reasoning. The diff already says what changed; this is the part a reader needs in six months. -->

## Checklist

- [ ] A test **fails without this change** and passes with it
- [ ] `dotnet build` is clean — warnings are errors here
- [ ] `dotnet test` passes
- [ ] Documentation updated if behaviour or guarantees changed
- [ ] `CHANGELOG.md` updated under `Unreleased`

## If this touches result semantics

- [ ] Results and errors are still immutable after construction
- [ ] The success path still does not allocate or box
- [ ] New combinators have async overloads and `Task<Result>` / `Task<Result<T>>` extensions
- [ ] Benchmark numbers included, if the change is justified by performance
