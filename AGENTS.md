# AGENTS.md

A web application to create and manage absences of employees. See [README.md](README.md) for the
overview and [docs/BOOTSTRAP.md](docs/BOOTSTRAP.md) for how the repository was built and why.

## Layout

```text
src/                the backend
src/Common/         building blocks every bounded context reuses
src/Contexts/       one folder per bounded context, four projects each
src/Hosts/          the web host that mounts the bounded contexts
tests/              tests for the backend
tests/Common/       tests for the building blocks, e.g. the dispatch of domain events
tests/Contexts/     one test project per bounded context
tests/Architecture/ rules that hold across all contexts, checked with ArchUnitNET
aspire/             the AppHost: which resources run and how they depend on each other
frontend/           the frontend built as Nx workspace, apps and packages
```

`AbsenceManagement.slnx` is the solution, in the XML `slnx` format.

## Commands

```bash
mise install          # the toolchain: .NET SDK, Node and pnpm, as pinned in mise.lock
dotnet build          # also writes frontend/openapi/AbsenceManagement.Api.json
dotnet test
dotnet run --project aspire/AbsenceManagement.AppHost   # runs everything, needs Docker
```

```bash
cd frontend && pnpm check   # typecheck + oxlint (including boundaries) + formatting check
```

## Tool versions

mise installs the toolchain. Every version is written down once:

| Tool     | Version lives in              | mise gets it via                                   |
| -------- | ----------------------------- | -------------------------------------------------- |
| .NET SDK | `global.json` → `sdk.version` | `idiomatic_version_file_enable_tools` in mise.toml |
| Node     | `mise.toml` → `node`          | declared there                                     |
| pnpm     | `mise.toml` → `pnpm`          | declared there                                     |

- Never add `dotnet` to `[tools]` in `mise.toml`, and never add a `packageManager` field to
  `frontend/package.json`. Each would be a second version that can drift, and pnpm would switch
  itself to the `packageManager` version, bypassing the one mise installed.
- `global.json` names a complete SDK version. mise installs `sdk.version` verbatim and ignores
  `rollForward`, which .NET applies to the SDKs that are installed.
- `mise.lock` is generated and committed: `mise install`, `mise upgrade` and `mise lock` write it,
  nobody edits it by hand. CI installs from it with `--locked`.
- `engines.node` in `frontend/package.json` is the range the workspace supports, not the version it
  is built with. mise does not read it.

## Backend rules

- Warnings fail the build (`TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` in
  `Directory.Build.props`). Never suppress one without a comment saying why.
- Central package management. No `Version=` in a `.csproj`, versions go into
  `Directory.Packages.props`. `TargetFramework`, `Nullable` and `ImplicitUsings` come from
  `Directory.Build.props`. Do not repeat them.
- One bounded context is one domain boundary and one physical unit: the folder
  `src/Contexts/<Name>/` with the four `<Name>.Api|Application|Infrastructure|Domain` projects.
  Folders, projects and code all say the same word - `AddBoundedContext`,
  `BoundedContextDbContext`, `BoundedContextBoundaryTests` - so there is no second vocabulary to
  translate. A new domain boundary gets its own folder, and none is ever split across two.
- Context boundary. `Absences.Application` references `Employees.Contracts` and nothing else of
  `Employees.*`. Data from another context is joined in the application layer, never in SQL. The
  two own separate databases, so there is no foreign key and no join across them.
- Business failures are values, not exceptions: return `Result` / `Result<T>` carrying an
  `Error`, created with `Error.Validation(...)`, `Error.NotFound(...)` or `Error.Conflict(...)`.
  `ToHttpResult()` maps `ValidationError` → 400, `NotFoundError` → 404, `ConflictError` → 409.
  `Error` is a closed hierarchy: never add a fallback arm to a `switch` over it, a new kind is
  meant to fail the build until it is handled.
- Handlers, repositories and queries are `internal`. Tests reach them through
  `InternalsVisibleTo`. Do not widen a type to public just to test it.
- Every state change of an aggregate raises a domain event in the same method, `Raise(...)` with a
  sealed record named in the past tense, declared in `<Aggregate>Events.cs` of the domain project.
  A reaction is an `IDomainEventHandler<T>` for one concrete event, in the application layer (one
  for `IDomainEvent` would never be called and fails on startup). The unit of work runs it while
  it saves, before the commit and inside its transaction, so a handler reads with LINQ and changes
  tracked entities of its own bounded context only. Saving and SQL of its own (`ExecuteUpdate`,
  `FromSql`, ...) are refused while handlers run. Anything outside that database - another bounded
  context, an e-mail - needs an outbox, which does not exist yet.
- Endpoints carry `.WithName()`, `.Produces<T>()` and `.ProducesProblems(...)`. They generate
  the OpenAPI document and therefore the TypeScript client. Return a declared response record, not
  an anonymous object.
- Adding a bounded context in `Program.cs`: the name in `AddPlaceholderConnectionStrings`,
  `Add<Name>BoundedContext()` and `Map<Name>BoundedContext()`.
- Use case tests run the real handlers and EF Core mapping against in-memory SQLite, domain tests
  need no fixture at all.
- The rules above the layering, the context boundary and the `internal` conventions are checked by
  `tests/Architecture/`. No rule there names a bounded context: they are regular expressions over
  the `<Name>.<Layer>` naming, so a new one is covered by being mounted in the host.

Migrations are generated, never written by hand:

```bash
dotnet ef migrations add <Migration> --project src/Contexts/<Name>/<Name>.Infrastructure --output-dir Persistence/Migrations
```

## Frontend rules

- Package-based Nx workspace: there is no `project.json`, tags and targets live under
  the `nx` key of each `package.json`.
- An import needs a declared dependency. A project may only import what its own `package.json`
  lists as `workspace:*`, and only what the `scope:`/`type:` tags allow (`pnpm lint`).
- `packages/shared/api-client/src/generated/` is generated. Never edit it, run `dotnet build`
  then `pnpm gen:api`. It is checked in.
- TypeScript is installed twice in `frontend/package.json`, both as aliases: `@typescript/native`
  is TypeScript 7.1 and provides `tsc`, `typescript` is `@typescript/typescript6` and provides the
  classic API that Nx 24.1 imports (7.1 has a different one). Do not point `typescript` at 7 until
  Nx lists it in its `peerDependencies`: the project graph fails with `ts.readConfigFile is not a
  function`.
- Nx and the packages it manages are updated with `nx migrate`, see
  [docs/COMMANDS.md](docs/COMMANDS.md#update-frontend-packages).
- oxlint and oxfmt, not ESLint and Prettier. Nx's boundary rule runs through the experimental
  `@nx/oxlint` bridge.
- No hardcoded user-facing text. Keys live in `packages/shared/i18n`, `en.ts` is the reference
  language and the default, `de.ts` is closed with `satisfies typeof en`.
- Pages belong in `feature`, requests in `data-access`, common presentational components in
  `shared/ui`. An app is a shell: which layout, which pages.
