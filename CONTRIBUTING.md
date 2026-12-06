# Contributing

Thank you for considering a contribution. Resultify sits in the error-handling path of every
application that uses it, so a bug here tends to show up as a failure that reads as a success, or the
other way round. The bar for correctness is set accordingly.

## Getting set up

You need the **.NET 11 SDK** (`global.json` asks for 11.0.100 or a later feature band) and, to run
the `net10.0` tests, the **.NET 10 runtime** — installing the .NET 10 SDK as well is the easy way.

```sh
dotnet build -warnaserror   # what CI runs; zero warnings expected
dotnet test                 # runs every test on net10.0 and on net11.0
```

The library targets `net10.0` (the LTS release) and `net11.0`. Code that needs .NET 11 — today the C# 15
union support in [`src/Resultify/Unions`](src/Resultify/Unions) — sits behind `#if NET11_0_OR_GREATER`,
and so do its tests. Everything else is shared and must build for both.

Runtime async is deliberately off; the comment on `ResultifyRuntimeAsync` in the project file says why.
`dotnet test -f net11.0 -p:ResultifyRuntimeAsync=true` runs the suite against a runtime-async build, as
CI does — run it in a separate clone or after a clean, because it compiles into the same `bin` folder.

The library project also sets `TreatWarningsAsErrors` with `AnalysisLevel` at `latest-recommended`,
and turns on the trimming and NativeAOT analyzers (`IsAotCompatible`), because the README promises
both. A warning is a build failure, not a suggestion.

## What a good change looks like

**Every behavioural change needs a test that fails before it.** Not a test that passes afterwards —
one that demonstrably fails first. A test that asserts the wrong behaviour is worse than no test, and
writing the test first is the only reliable defence.

**Keep the documented guarantees.** In particular:

- *Immutability.* Nothing may let a result or an error change after construction.
- *A zero-allocation success path.* `Result` and `Result<T>` stay `readonly struct`, and nothing boxes
  them. That includes union pattern matching on .NET 11, which `UnionTests.Matching_ShouldNotAllocate`
  pins against a Release build.
- *Async parity.* A new combinator gets its async overload and its `Task<Result>` / `Task<Result<T>>`
  extension, and the extension awaits with `ConfigureAwait(false)` and delegates to the instance
  method, so every form behaves identically.
- *Null arguments* throw `ArgumentNullException`, including from async members (as a faulted task).

**Explain the "why" in comments, not the "what".** The code says what it does. Comments should say why
it does it that way, and especially why an obvious-looking alternative is wrong.

## Things that will be pushed back on

- Adding a runtime dependency. There are none, and that is a feature.
- Making `Result` or `Result<T>` a class, or adding an interface that would box them — see
  [docs/design-decisions.md](docs/design-decisions.md).
  The one exception is the C# 15 union contract (`IUnion` and the nested `IUnionMembers`): the compiler
  calls it through constrained calls, which do not box.
- Un-sealing or overriding `Error.ToString()`. The sealed format is what keeps metadata and stack
  traces out of logs.
- Global configuration or static mutable state.
- Catching `OperationCanceledException` in `Try` or `TryAsync`.

If your change contradicts one of these, that is fine — but argue the decision in the issue or pull
request; do not route around it.

## Versioning and breaking changes

Resultify follows semantic versioning, and "breaking" includes behaviour existing code can observe,
not just signatures. 2.0.0 changed no member at all and was still a major version, because three
behaviours changed. So did 3.0.0: becoming a union type on .NET 11 only added members, but it changes
what one pattern means and how System.Text.Json treats a result.

| Change | Bump |
|---|---|
| A fix no correct caller can observe | patch |
| A new public member | minor |
| Removing or re-signing a member, or changing observable behaviour — an output format, an exception thrown, what a cast allows | **major** |

Record every user-visible change under `Unreleased` in [CHANGELOG.md](CHANGELOG.md). A major version
also gets an *Upgrading from N.x* section there, as 2.0 and 3.0 did.

### Breaking-change check

`EnablePackageValidation` and `PackageValidationBaselineVersion` in
[`src/Resultify/Resultify.csproj`](src/Resultify/Resultify.csproj) make every `dotnet pack` download that
published release (today `3.0.0`) and compare the new package with it. Removing or changing a published
member fails the pack with `CP0002` and similar errors, naming the member. A major release is the one
place to accept a break: pack once with `-p:ApiCompatGenerateSuppressionFile=true`, which writes the
accepted differences to a `CompatibilitySuppressions.xml` next to the project, and commit that file with
the change.

Package validation cannot see behaviour, so describe any behavioural change in the pull request, and
decide its version bump by the table above.

It compares compiled metadata, so pack with a current SDK (CI uses the newest .NET 11 SDK). Older
compilers — at least the one in the 10.0.1xx SDKs — write the nullability of C# 14 extension-block type
parameters differently, which shows up as false `CP0021 Cannot add constraint 'notnull'` errors on the
`Task<Result<T>>` extensions.

## Commit messages

Explain the reasoning, not just the change. A reader six months from now needs to know why, and the
diff already tells them what.

## Releasing

Publishing to NuGet happens one way, and only one way — the same as for Riddersholm.EventBus and
Riddersholm.Money:

1. Set `<Version>` in [`src/Resultify/Resultify.csproj`](src/Resultify/Resultify.csproj) to the version
   you are releasing and merge that to `main`. It is the version local builds and pull-request builds
   get; the release itself takes its version from the tag. In the same change, move the `Unreleased`
   entries in [CHANGELOG.md](CHANGELOG.md) under a heading for the version, dated today.
2. Tag the merge commit — `git tag v2.1.0 && git push origin v2.1.0`.
3. **Publish a GitHub Release for that tag.** This is what triggers the publish job in
   [`pipeline.yml`](.github/workflows/pipeline.yml); the tag alone does nothing. Use the changelog
   entry as the release notes, and tick *Set as a pre-release* for an `-rc`/`-beta` version.
4. Once a stable release is on nuget.org, raise `PackageValidationBaselineVersion` to it.

The release run builds with `-warnaserror`, runs the tests and packs (with package validation) before
the publish job pushes anything, so a release cannot ship something CI would have rejected. The package
version is the tag with the leading `v` stripped, used as-is, so tag plain versions only (`v2.1.0`,
`v2.1.0-rc.1`). The push uses `--skip-duplicate`, so re-running a half-finished release is safe.

There is **no `NUGET_API_KEY` secret**, deliberately. The workflow authenticates with
[Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing): GitHub mints an
OIDC token for the run, and NuGet exchanges it for an API key that expires in an hour. It is already set
up; for reference, the nuget.org policy (*your profile → Trusted Publishing*) is:

| Field | Value |
|---|---|
| Policy name | `Resultify-GitHubActions` |
| Repository owner | `Riddersholm1` |
| Repository | `Resultify` |
| Workflow file | `pipeline.yml` |
| Environment | *(empty)* |

### Repository settings

- **`NUGET_USER`** variable (Settings → Secrets and variables → Actions → *Variables*) — the nuget.org
  profile name that owns the policy. Renaming or moving `pipeline.yml` breaks the match until the
  policy is updated.
- **`CODECOV_TOKEN`** secret — enables the coverage upload. The step never fails the build without it.

## Reporting a security issue

Please do not open a public issue — see [SECURITY.md](SECURITY.md).

## Code of conduct

Everyone taking part is expected to follow the [Code of Conduct](CODE_OF_CONDUCT.md).
