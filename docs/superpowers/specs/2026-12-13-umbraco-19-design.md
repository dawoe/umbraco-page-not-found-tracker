# Umbraco 19 support and the v18 maintenance branches

Status: draft for approval (2026-12-13). GitHub issue: to be created by the maintainer (see Order).

## Intent

`develop` and `main` follow the newest Umbraco major. Umbraco 19.0.0 shipped, and package 18.0.0 is on NuGet. This is the
second run of the pattern set by spec 12 (`2026-12-01-umbraco-18-design.md`):

- the 18 line moves to its own branches, `v18/develop` and `v18/main`;
- `develop` moves to Umbraco 19, with a new `Website-V19` test site.

Package 19.0.0 is functionally identical to 18.0.0, with one addition. On Umbraco 19, the Clean starter kit registers its
own last-chance content finder, and that silently turns off tracking of missing pages. The package gets one small public
method that puts its finder back, and the docs explain when and how to use it.

## Goals

- **Three maintained lines, each with working CI.**
  - `v17/*` builds 17.x; nothing changes there.
  - `v18/develop` / `v18/main` build, test and release package 18.x for Umbraco 18.3 and later 18.x.
  - `develop` / `main` build, test and release package 19.x for Umbraco 19.0 and later 19.x.
- **Same features on 19.** Package 19.0.0 behaves like 18.0.0 on Umbraco 19: 404 page, tracking, dashboard, redirects,
  blocking, rule editing, delete, export, retention and the extension points. It passes the same unit, integration and
  E2E tests, with the same zero-warning build.
- **Functional parity, not visual parity.** As for 18: where Umbraco 19's backoffice renders or behaves differently,
  19 wins, and tests and docs follow.
- **A way back for page tracking.** A site where another package replaced the package's last-chance finder (Clean 19
  does) can restore it with one documented call, and the test site uses that same call.
- **A new test site, `test-sites/Website-V19`.** It is set up like `Website-V18`, with the same five launch profiles and
  four committed SQLite scenario databases built fresh on Umbraco 19 and Clean 19.0.0-rc04.

## Non-goals

- No new features beyond the finder method.
- No multi-targeting; one major per line.
- No change to the 17 or 18 line's behaviour. On `v18/*` only branch, workflow, version, link and CLAUDE.md changes are
  made. The finder method is not backported: Clean 7 and 8 register no last-chance finder.
- **No fight over the 404 slot (maintainer decision).** The package does not detect, wrap or override another package's
  last-chance finder automatically. The docs explain it, and the site opts in with the new method.
- **The stale-response guard stays out.** Umbraco 19's collection context ignores a list response a newer request
  replaced, and the package's copied `_requestCollection` override does not. That was already so on 18; adopting the
  guard (or the new `_setCollectionData` hook) is new behaviour, not part of the port.
- No automation for porting fixes between lines.

## Anti-goals (a failure even if it technically works)

- An 18 beta or release built from the 19 code, or the reverse. An 18 beta that sorts above or collides with a 19 beta
  on MyGet.
- A Clean 19 site losing page tracking with nothing in the docs telling its developer why or what to do.
- The test site passing E2E through a workaround the docs do not describe (for example the reflection hack from the
  trial build). CI must exercise the documented route.
- Making the finder class, its constructor or its dependencies public contract.
- API routes, operation IDs, generated client function names, settings or tables changing as a side effect of the port.
- Losing the ability to run the 18 test site on the v18 branches.

## Approaches considered

**Supporting several majors.** Decided in spec 12 and kept: separate branches per major, fixes cherry-picked by hand.

**Building the V19 scenario databases.** As for 18: a fresh install per profile on Umbraco 19 and Clean 19, with the
scenario content rebuilt through MCP. The maintainer chose to build on the Clean release candidate (19.0.0-rc04) now
rather than wait for a stable Clean 19. Accepted cost: the databases may need rebuilding when Clean 19 ships stable.

**How a site gets page tracking back when another package replaces the finder.**

- **A. Default behaviour unchanged, documented, plus a public opt-in method (chosen by the maintainer).**
  - The rejected alternative was "always track": detect or wrap whichever finder another package registers.
  - Option A keeps the package from fighting other packages over the 404 slot. The cost is one line of code in affected
    sites.
- **How the opt-in is exposed:**
  - **1. A public `IUmbracoBuilder` extension method; the finder class stays internal (chosen).** One stable method that
    does exactly what the docs say. The public API grows by one method.
  - 2. Make `PageNotFoundLastChanceFinder` public, so sites call Umbraco's
    `SetContentLastChanceFinder<PageNotFoundLastChanceFinder>()`. Rejected: the class, its constructor and its
    dependencies would become contract, and it invites subclassing.
  - 3. A setting that re-registers the finder after all composers. Rejected: Umbraco offers packages no hook after every
    composer, so it would need fragile ordering tricks, which is the fight the maintainer ruled out.

## Findings that shaped this (throwaway build, 2026-12-12)

A scratch clone of `develop` (`3f206be`) was built against Umbraco 19.0.0 in `C:\forks\pnft19-spike`. Nothing was
committed.

- **Versions that changed.**
  - Umbraco 19.0.0 targets **net11.0**.
  - EF Core goes to 11.0.1 (`Microsoft.EntityFrameworkCore.Design` 11.0.1, `dotnet-ef` 11.0.1). OpenIddict goes to
    7.7.2, transitively.
  - `Umbraco.Cms.Tests.Integration` 19.0.0 needs `Microsoft.NET.Test.Sdk` 18.11.1, and still pins NUnit 3.14.0 and
    Moq 4.21.0.
  - `Microsoft.Extensions.TimeProvider.Testing` goes to 11.0.1.
  - The .NET 11 SDK (11.0.101) is installed on the development machine.
- **C#.** No compile error and no new compiler or analyzer warning; no source change was needed.
- **Tests and checks.** All passed unchanged:
  - unit tests 98 + 385; integration 303/303, SQL Server included (LocalDB `pnft-test`);
  - `check-pending-model-changes.ps1`: no pending changes for either provider on EF Core 11;
  - `check-doc-samples.ps1` and `check-doc-links.ps1`.
- **Pack.** It produced a complete package under `lib/net11.0`, with all six dlls and the client bundle. Two files
  hardcode .NET 10:
  - `.github/scripts/check-package.ps1` (`lib/net10.0/...`);
  - all three workflows (`dotnet-version: '10.x'`).
- **NU1903.** Restore warns about `Microsoft.Bcl.Cryptography` 10.0.2 (GHSA-jhxf-6qff-p2jg, published 2026-12-10).
  - It comes in through `Umbraco.Cms.Persistence.EFCore` → `Microsoft.Data.SqlClient` 7.1.2.
  - `develop` on 18 has the same warning today. The patched versions are 10.0.16 and 11.0.1.
  - **Not patched (maintainer decision).** The package does not pin transitive packages to clear advisories; that is
    up to the sites that use it, which control their own dependency versions.
- **Client.**
  - `@umbraco-cms/backoffice` 19.0.0 (UUI 2.2.1): `tsc`, `check-samples`, Vitest (162) and the Vite build pass unchanged.
  - Unlike 18, some of the internals the package overrides or depends on changed in 19:
    - `collection-default.context.js` added the latest-request guard and `_setCollectionData`, and removed the
      deprecated `requestCollection()` and `get/setLastSelectedView()`. The package overrides the protected
      `_requestCollection()`, which still exists, and uses none of the removed members.
    - Entity actions gained optional action groups (`group` on the manifest, `entityActionGroup` extensions). The
      bundle's inline action is now the first action by group, then weight. The package's actions have no group, so
      their order is by weight as before.
    - `umb-collection-view-element-base`, the table collection view, the entity actions table column view and the text
      filter are byte-identical to 18.3.2.
- **Test site on 19.**
  - The V18 `single-site` database (18.3.2 + Clean 8) upgraded unattended to Umbraco 19.0.0 with Clean 19.0.0-rc04,
    and pages rendered.
  - Clean 19.0.0-rc04 depends on Umbraco 19.0.0-rc2 (a lower bound), and installs on 19.0.0 stable.
- **The finding behind the new method.**
  - The first E2E run failed 20 of 31 tests: page 404s were not tracked, file 404s were.
  - Clean 19 (`Clean.Core` 19.0.0-rc04) has a `CleanCoreComposer` that calls `SetContentLastChanceFinder` with its own
    `ErrorPageLastChanceFinder`. It runs after the package's composers, so it replaces the package's finder.
  - Clean's finder tries Umbraco's `ContentFinderByConfigured404`, then a published `error` child of the site root.
  - Visitors still get Clean's Error page with status 404, but the package's finder never runs, so nothing is recorded.
    The file path is unaffected, because it runs in the package's middleware.
  - `Clean.Core` 8.0.2 has no last-chance finder.
  - With a test-site composer marked `[ComposeAfter(typeof(CleanCoreComposer))]` that re-registered the package's
    finder, page 404s were tracked again and **all 31 E2E tests passed** on Umbraco 19, using
    `@umbraco-cms/acceptance-test-helpers` 19.0.0.
- **Tooling.**
  - `@umbraco-cms/mcp-dev` 19.0.0 needs Node `^22.23.4 || ^24.22.1 || >=26.12.1`. The machine runs 24.22.1 and CI
    24.23.0, so Node stays as is.
  - `@umbraco-cms/backoffice` 19.0.0 needs Node `>=24.13`.

## Part 1: the v18 branches

1. **Create and push the branches.** Create `v18/develop` from `develop` (currently `3f206be`) and `v18/main` from
   `main` (currently `ce45b9f`, which released 18.0.0), and push them. Pushing needs the maintainer's go-ahead at that
   moment.
2. **One PR into `v18/develop`** (from a branch such as `feature/v18-branches`) with:
   - **Workflows.**
     - `pr-validation.yml` triggers on PRs to `v18/develop`.
     - `beta-release.yml` triggers on pushes to `v18/develop`.
     - `release.yml` runs only when `github.ref == 'refs/heads/v18/main'`.
     - Nothing else in the workflows changes.
   - **Version.** `VersionPrefix` and `AssemblyVersion` go to `18.0.1`, so 18 betas sort above the released 18.0.0 and
     never collide with 19 betas.
   - **NuGet readme links.** The absolute links in `src/assets/readme.md` point at `blob/v18/main` instead of
     `blob/develop`.
   - **CLAUDE.md.** The branch section names `v18/develop` and `v18/main` as the 18 integration and release branches.
     18 fixes branch off `v18/develop`. The rest stays 18-specific.
3. **Releasing later.** Merging `v18/develop` into `v18/main` for a later 18.x release is the maintainer's timing.

`umbraco-marketplace.json` stays one listing, read from the default branch. The NuGet trusted-publishing policy names
the repository and `release.yml`, so it covers all three lines (as found for v17).

## Part 2: `develop` on Umbraco 19

One feature branch off `develop`, `feature/<issue>-umbraco-19`, in one PR into `develop`.

### Package and build

- **Target framework.** `net11.0` in `src/Directory.Build.props`.
- **Umbraco range.** `[19.0.0,20.0.0)` for every Umbraco package in central package management, including
  `Umbraco.Cms.Tests.Integration` (the tests restore 19.0.0, the range floor).
- **EF Core tooling.** `Microsoft.EntityFrameworkCore.Design` 11.0.1, and `dotnet-ef` 11.0.1 in
  `.config/dotnet-tools.json`. Keep both at the EF Core version Umbraco 19 resolves.
- **Test packages.** `Microsoft.NET.Test.Sdk` 18.11.1 and `Microsoft.Extensions.TimeProvider.Testing` 11.0.1. NUnit
  3.14.0 (the `VersionOverride` in the integration project) and Moq 4.21.0 stay.
- **Lock files.** All `packages.lock.json` files are regenerated.
- **Version.** `VersionPrefix` and `AssemblyVersion` go to `19.0.0`.
- **Zero warnings, except NuGet audit warnings.** The build stays at zero compiler and analyzer warnings.
  - NuGet audit warnings about transitive packages (NU1901 to NU1904, today NU1903 for `Microsoft.Bcl.Cryptography`)
    are accepted. The package does not pin transitive packages to clear them; patching is up to the sites that use it
    (maintainer decision).
  - Do not turn them off with `NuGetAudit`/`NoWarn` either: they stay visible to whoever builds the solution.
- **CI.**
  - All three workflows install `dotnet-version: '11.x'`.
  - `check-package.ps1` expects `lib/net11.0/...`. My call: read the target framework from the package rather than
    hardcoding it again, if that stays simple; otherwise hardcode `net11.0`.
  - The script's self-test follows.
  - Node stays 24.23.0.

### The finder method (the one functional addition)

- **What it is.** A public extension method on `IUmbracoBuilder` that registers the package's
  `PageNotFoundLastChanceFinder` as Umbraco's last-chance finder. It does exactly what `AddPageNotFoundTracker()` does
  for the finder today: `SetContentLastChanceFinder<PageNotFoundLastChanceFinder>()`, which is `AddUnique`.
  - **Name (my call).** `SetPageNotFoundTrackerLastChanceFinder()`, after Umbraco's own `SetContentLastChanceFinder`.
  - **Location.** It lives in a public static class. The existing `UmbracoBuilderExtensions` in Infrastructure is
    internal, so it cannot go there.
  - **Namespace (left to the builder).** It must be reachable for a site that references only the NuGet package. All
    sibling dlls ship in the package, so a public type in Infrastructure is fine. The same namespace as
    `UsePageNotFoundTracker()` (`Umbraco.Community.PageNotFoundTracker.Extensions`) is the obvious choice.
  - **Internal use.** `AddPageNotFoundTracker()` calls the new method instead of registering the finder inline, so
    there is one registration path.
- **Behaviour.**
  - **Idempotent.** Calling it more than once leaves one registration.
  - **Effect.** After it runs, the package's finder is the last-chance finder. When the package's resolver finds no 404
    page, the finder falls back to Umbraco's `ContentFinderByConfigured404`, as today. It never falls back to the
    finder it replaced: with Clean 19, Clean's own Error page lookup is then gone.
  - **Keeping Clean's Error page.** A Clean site sets `NotFoundPageDocumentTypeAlias` to `error`. The test site already
    does, and the docs say so.
- **Usage.** A site calls it from a composer that runs after the other package's composer, for Clean:

  ```csharp
  [ComposeAfter(typeof(CleanCoreComposer))]
  public sealed class PageNotFoundTrackerFinderComposer : IComposer
  {
      public void Compose(IUmbracoBuilder builder) => builder.SetPageNotFoundTrackerLastChanceFinder();
  }
  ```

  `[ComposeAfter(typeof(PageNotFoundTrackerComposer))]` alone is not enough: it does not order the site's composer
  against the other package's composer.
- **Tests.**
  - **Unit.** The method registers the finder as the single `IContentLastChanceFinder`, and is idempotent.
  - **Integration, in the real composition.** A probe composer in the test assembly replaces the finder, the way Clean
    does. A second composer, ordered after the probe, calls the method. A page 404 is then tracked. Without the second
    composer it is not, which pins the problem itself.
  - **Existing tests.** `ComposerOrderTests` and the last-chance finder tests stay green.
- **Docs.**
  - **Owner page (my call): `docs/how-it-works.md`, under "How a 404 is detected".** It states:
    - another package that registers its own last-chance finder after this one, such as the Clean starter kit for
      Umbraco 19, takes over missing pages;
    - visitors then get that package's 404 page, and missing pages are no longer tracked; missing files still are;
    - how to restore tracking: the composer above, quoted from a compiled sample in `src/samples/...`;
    - setting `NotFoundPageDocumentTypeAlias` keeps a page shown.
  - **Troubleshooting.** `docs/troubleshooting.md` gets the symptom "Missing pages are not tracked, missing files are"
    and links to that section.
  - **Getting started.** `docs/getting-started.md` mentions it where it talks about Clean.
  - **Samples.** The samples project then references the Clean.Core package or a stand-in. If a stand-in is used, the
    sample's attribute must still read `[ComposeAfter(typeof(CleanCoreComposer))]` so the docs are copy-pasteable;
    otherwise quote a generic "the other package's composer" version and show the Clean line in prose. Left to the
    builder.

### Client

- **Backoffice.** `@umbraco-cms/backoffice` goes to `~19.0.0`. `lit` and `@hey-api/openapi-ts` stay within the
  backoffice's peer ranges (`lit` ^3.3.1, `@hey-api/openapi-ts` >=0.99 <1).
- **No source change expected.** The trial build needed none.
- **Comments and CLAUDE.md.** Re-word the comments and CLAUDE.md entries that say "17.8 internals" where 19 changed them,
  so they describe what 19 actually does:
  - `collection-default.context.js`: the latest-request guard and `_setCollectionData` exist upstream, and the
    package's override does not use them;
  - action groups and the bundle's first-action rule.
- **Re-check in a running 19 site.** Every "re-check on every upgrade" item in CLAUDE.md, as for 18: tab order (weights
  5 and 4), inline versus dropdown row actions, pagination texts, the picker's shadow DOM path, and the selection
  internals.
- **Regenerating the client.** Regenerate it against a running V19 site. Commit only the real changes. None are
  expected, since the API does not change.

### E2E

- **Helpers.** `@umbraco-cms/acceptance-test-helpers` goes to 19.0.0 (Playwright resolved 1.66.0 in the trial). Only
  the version changes.
- **Target.** CI runs E2E against `test-sites/Website-V19` `single-site` on 44401.

### The V19 test site

- **Project.** `test-sites/Website-V19/Website-V19.csproj`:
  - `Umbraco.Cms` and `Umbraco.Cms.DevelopmentMode.Backoffice` 19.0.0 (my call: pinned exact, as V18 pins 18.3.2);
  - `clean` 19.0.0-rc04;
  - `RootNamespace` `Website_V19`, the same four project references and the same Razor settings as V18;
  - `IsPackable=false`.
  - It replaces `Website-V18` in the `.slnx`. `Website-V18` stays on disk, unbuilt on `develop` (as V17 did on 18).
- **Files carried over from V18.**
  - `Program.cs` with the `docs:begin program-pipeline` markers. `getting-started.md`'s sample path moves to V19.
  - `TestSetup/McpApiUserComposer.cs`, `appsettings.json` (`NotFoundPageDocumentTypeAlias: error`), `_ViewImports.cshtml`
    if Clean 19 still does not ship it, and the `.gitignore` entries.
- **New: `TestSetup/PageNotFoundTrackerFinderComposer.cs`.** The documented composer
  (`[ComposeAfter(typeof(CleanCoreComposer))]`, calling the new method). It is not Development-only: the site needs it
  in every environment, as a real site would.
- **Launch profiles.** The same five profiles, ports, database names, connection strings and test-only credentials as
  V18.
- **Scenario databases.** Built fresh per profile on Umbraco 19.0.0 + Clean 19.0.0-rc04 through MCP `@19`, following
  the CLAUDE.md recipe:
  - the same scenario shape as V18: two sites with port-qualified domains, three cultures with variant Home, About,
    Features and Error pages, dictionary translations, and an `Error` page per root;
  - finished the same way: WAL folded, runtime rows and every package trace removed, then committed deliberately;
  - where Clean 19 differs from Clean 8 (document types, block structure, whether an Error page exists), the recipe is
    adapted and the differences go into CLAUDE.md;
  - the `sql-server` profile again has no committed database.
- **MCP.** `.mcp.json` and `.vscode/mcp.json` move to `@umbraco-cms/mcp-dev@19`, both files together. This session's
  MCP servers did not connect. The 18 databases were built with a scripted stdio client, and the same route is
  acceptable.

### Docs and CLAUDE.md

- **Which package fits which Umbraco.** `docs/README.md` owns the compatibility statement:
  - 17.x for Umbraco 17.8 and later 17.x;
  - 18.x for Umbraco 18.3 and later 18.x;
  - 19.x for Umbraco 19.0 and later 19.x, on **.NET 11**;
  - with links to the 17 and 18 docs on `v17/main` and `v18/main`.
- **Pages that state the line.** `README.md`, `src/assets/readme.md` and `docs/getting-started.md` (requirements, the
  .NET version, the sample path) state the 19 line or link to the statement. Search the docs for "Umbraco 18",
  ".NET 10" and `net10.0`.
- **The finder method.** As described under The finder method.
- **CLAUDE.md on `develop`** describes the 19 line:
  - versions and ranges, net11.0, EF Core 11 and `dotnet-ef` 11;
  - the branch model with both `v17/*` and `v18/*`;
  - the V19 test site, its Clean rc, the finder composer and the rebuild recipe;
  - MCP `@19` and the E2E helper version;
  - the Clean 19 finding, the new method and its tests;
  - the changed backoffice internals (see Client);
  - a "Umbraco 19 (spec 13)" section with the verification results.
- **Facts not re-verified on 19** keep their "verified on 17.8" or "18.3" wording.

### Verification (definition of done)

- **Build and tests.**
  - The build has zero compiler and analyzer warnings (NuGet audit warnings are accepted, see Package and build).
  - Unit tests, and integration tests on SQLite and SQL Server (LocalDB, from PowerShell).
  - Vitest, `check-samples`, the three doc checks and `check-pending-model-changes.ps1`.
- **Pack.** Pack plus `check-package.ps1`, in a fresh clone.
- **E2E.** The full suite against V19 `single-site` with `FlushInterval=00:00:01`, without workarounds.
- **Consumer site.** A minimal Umbraco 19.0 site under a short path, referencing the packed nupkg:
  - API routes answer 401 anonymously; the OpenAPI document and `entry-point.js` are served; a file 404 is tracked;
    migrations apply.
  - The same site with the `clean` 19 rc and the documented composer tracks a page 404.
- **Upgrade from 18 with data.** A copy of a V18 `single-site` database with tracked rows and a block rule, run on 19:
  Umbraco upgrades unattended, the package applies no migration, and the rows and the rule survive and work.
- **Manual scenario checks,** as recorded for 18:
  - `multi-site-aliases` and `multi-language`: 404 page and file 404 per site and culture, tracked rows with domain and
    culture, a redirect, and a scoped block;
  - `multi-site-hostnames` via `curl --resolve`;
  - `sql-server` on its own LocalDB database, dropped afterwards.
- **Recording.** Results go into CLAUDE.md, including what was not checked.

## Left to the builder

- The finder method's namespace and file; whether `check-package.ps1` derives the target framework or hardcodes it.
- How the docs sample refers to `CleanCoreComposer`: a package reference in the samples project, or a stand-in with the
  Clean line in prose.
- How the integration probe imitates Clean's registration.
- Adapting the MCP rebuild recipe to Clean 19's actual content.
- Splitting Part 2 into commits, and the order of the work inside the PR.

## Order

1. Part 1 (`v18/*` branches and their PR), so the 18 line is safe before `develop` changes. Pushes need the
   maintainer's go-ahead.
2. The maintainer creates the GitHub issue for the 19 work and gives its number. Then Part 2 starts on
   `feature/<issue>-umbraco-19`.
3. Releasing 19.0.0 (merging `develop` into `main` and running `release.yml`) is the maintainer's step after the PR.
   Bumping `develop`'s version after that release follows the CLAUDE.md rule.
