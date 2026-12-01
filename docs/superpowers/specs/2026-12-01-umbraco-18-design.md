# Umbraco 18 support and the v17 maintenance branches

Status: draft for approval (2026-12-01). GitHub issue: #27.

## Intent

`develop` and `main` follow the newest Umbraco major. Umbraco 17 is an LTS release, and package 17.0.0 is already on
NuGet. Its line moves to its own branches (`v17/develop`, `v17/main`), so it can keep getting fixed and released. Then
`develop` moves to Umbraco 18. This is the first step of "`develop` follows the newest Umbraco". When Umbraco 19 ships,
the same pattern repeats (`v18/*` branches, a `Website-V19` test site).

Bug fixes are cherry-picked between the lines where they apply. There is no automatic forward merge from `v17/develop`
into `develop`.

## Goals

- Two maintained lines, each with working CI:
  - `v17/develop` / `v17/main` build, test and release package 17.x for Umbraco 17.8 and later 17.x.
  - `develop` / `main` build, test and release package 18.x for Umbraco 18.
- Package 18.0.0 is functionally identical to 17.0.0 on Umbraco 18: 404 page, tracking, dashboard, redirects, blocking,
  rule editing, delete, export, retention and the extension points. It passes the same unit, integration and E2E
  tests, with the same zero-warning build.
- **Functional parity, not visual parity (maintainer decision).** Same features, the same results and the same API.
  Where Umbraco 18's backoffice renders or behaves differently, 18's behaviour is accepted. The E2E tests, the docs
  (for example `dashboards.md`) and CLAUDE.md are updated, rather than restoring 17's behaviour with more overrides of
  Umbraco internals. Examples: UUI 2 styling, inline button versus dropdown for row actions, dashboard tab order.
- A new test site `test-sites/Website-V18`, set up like `Website-V17`: the same five launch profiles, with four committed
  SQLite scenario databases built fresh on Umbraco 18 through the Umbraco MCP servers.

## Non-goals

- No new features, and no adoption of Umbraco 18-only features beyond what the port requires.
- No multi-targeting: one codebase that builds for both 17 and 18 is explicitly not wanted.
- No changes to the 17 line's behaviour. On the v17 branches only branch, workflow, version, link and CLAUDE.md changes
  are made.
- No Umbraco 19 work, except removing one client API that is deprecated in 18 and removed in 19 (see Client).
- No automation for porting fixes between lines.

## Anti-goals (a failure even if it technically works)

- A 17 beta or release built from the 18 code, or the reverse. A 17 beta that sorts above or collides with an 18 beta
  on MyGet.
- The generated client's function names or the API routes changing as a side effect of the OpenAPI port. Consumers'
  custom forms and actions, and the docs samples, depend on them.
- Scenario databases that differ in shape from the 17 ones: domains, languages, two sites and culture-variant pages
  must match, so the documented manual checks still hold.
- Losing the ability to run the 17 test site on the v17 branches.

## Approaches considered

**Supporting two Umbraco majors.**

- A. **Separate branches per major (chosen by the maintainer).** Each line builds against one Umbraco major, and fixes are
  cherry-picked. Simple builds; the cost is porting fixes by hand.
- B. Multi-targeting one codebase (conditional package versions and `#if`). One place for fixes, but every build,
  lock file and test project doubles, and the client cannot be multi-targeted at all. Rejected.

**Building the V18 scenario databases.**

- A. **Fresh install per profile, scenario content rebuilt through MCP (chosen).** The databases are what a new
  Umbraco 18 + Clean 8 user gets, and the result is a clean baseline the 19 step can repeat. Most manual work.
- B. Copy the V17 databases and let Umbraco 18 upgrade them unattended. Fast and keeps ids, but leaves Clean 7 content
  under the Clean 8 package and views, plus 17-era history. Rejected.
- C. Only `single-site` fresh now, the others later. A smaller first PR, but the multi-site and multi-language manual
  checks would wait. Rejected.

**The V17 test site on `develop`.** The maintainer chose to keep the `test-sites/Website-V17` folder on disk on
`develop`, but out of the `.slnx`. On `develop` it cannot build: it pins Umbraco 17.8 and project-references the package
projects, which now pull in Umbraco 18. That is accepted: it is reference material there, and it stays fully working on
the v17 branches.

## Findings that shaped this (throwaway build, 2026-12-01)

A scratch clone was built against Umbraco 18.3.2 and `@umbraco-cms/backoffice` 18.3.2. Nothing was committed.

- **C#.**
  - The only compile break is the OpenAPI setup. Umbraco 18 replaced Swashbuckle with Microsoft.AspNetCore.OpenApi, so
    `ConfigureSwaggerOptions` (`SwaggerGenOptions`, `BackOfficeSecurityRequirementsOperationFilterBase`) and
    `TrackedUrlsOperationIdHandler` (`IOperationIdHandler`) no longer exist upstream.
  - With those two stubbed out, all unit tests (98 BackOffice, 379 Infrastructure) and the SQLite integration tests
    passed (208 passed, 92 SQL Server cases skipped). The only failure was `OpenApiDocument_ContainsTheOperationIds`.
  - New warnings: `IRedirectUrlService.Register(...)` and `Delete(Guid)` are obsolete since 18.1 (scheduled for removal
    in 20), in `UmbracoRedirectProvider` and in tests.
  - EF Core (10.0.12), OpenIddict and the target framework (net10.0) are unchanged.
- **Client.**
  - `tsc`, `check-samples`, Vitest (162 tests) and the Vite build pass unchanged.
  - The 17.8 internals the collection bases override (`UmbCollectionViewElementBase`, entity actions column and
    dropdown, text filter) are byte-identical in 18.3.2. Runtime behaviour in a running 18 site is not yet verified.
  - Passing `entityType`/`unique` through the table column `value` is deprecated in 18 and removed in 19 (Umbraco PR
    #22163).
- **Tooling.**
  - `@umbraco/playwright-testhelpers` is deprecated; the replacement is `@umbraco-cms/acceptance-test-helpers` (18.3.x).
  - Clean 8.0.2 depends on Umbraco 18.3.1.
  - `@umbraco-cms/mcp-dev` 18.x requires Node ^24.22.1. CI and this machine run 24.13.1.
  - UUI 2 has a visual refresh. The E2E pagination texts and the document picker's shadow DOM may differ.

## Part 1: the v17 branches

1. Create `v17/develop` from `develop` (currently `ff92e4b`) and `v17/main` from `main` (currently `60bd3e7`, which
   released 17.0.0), and push them. Pushing needs the maintainer's go-ahead at that moment.
2. One PR into `v17/develop` (from a branch such as `feature/v17-branches`) with:
   - **Workflows.**
     - `pr-validation.yml` triggers on PRs to `v17/develop`.
     - `beta-release.yml` triggers on pushes to `v17/develop`.
     - `release.yml` runs only when `github.ref == 'refs/heads/v17/main'`.
     - Nothing else in the workflows changes.
   - **Version.** `VersionPrefix` and `AssemblyVersion` go to `17.0.1`, so its betas sort above the released 17.0.0 and
     never collide with 18 betas on MyGet.
   - **NuGet readme links.** The absolute links in `src/assets/readme.md` point at `blob/v17/main` instead of
     `blob/develop`, because `develop` will hold the 18 docs. The already-published 17.0.0 readme keeps its
     `develop` links. That is accepted: the next 17.x release fixes it.
   - **Marketplace.** `umbraco-marketplace.json` stays as is (one listing, read from the default branch).
   - **CLAUDE.md.** It describes the branch model: `v17/develop` is the 17 integration branch, `v17/main` the 17 release
     branch, feature branches for 17 fixes branch off `v17/develop`, and fixes are cherry-picked between lines. The
     sentence "There is no `v17/develop`" goes. The rest of CLAUDE.md stays 17-specific.
3. Once that PR is merged, `v17/develop` gets merged into `v17/main` through a PR when the next 17.x is released. That
   is maintainer timing, not part of this work.

The NuGet trusted-publishing policy names the repository and the workflow file (`release.yml`), not a branch, so it
covers both lines. If the policy turns out to name an environment or a branch, the maintainer adjusts it.

## Part 2: `develop` on Umbraco 18

All of this happens on one feature branch off `develop`, named `feature/<issue>-umbraco-18` after the new GitHub issue,
in one PR into `develop`.

### Package and build

- **Umbraco range.** Central package management pins the Umbraco packages to `[18.3.0,19.0.0)` (my call: the latest
  18 minor at the time, as 17 used 17.8.0; the integration tests restore 18.3.0, the lowest version in the range).
  `Umbraco.Cms.Tests.Integration` uses the same range. `Microsoft.EntityFrameworkCore.Design` stays 10.0.12 (the EF
  Core version Umbraco 18.3 resolves). Lock files are regenerated.
- **Version.** `VersionPrefix` and `AssemblyVersion` go to `18.0.0`.
- **Test project pins.** NUnit 3.14.0 in the integration test project stays (`Umbraco.Cms.Tests.Integration` 18.3
  still pins it). Re-check the other test package pins that CLAUDE.md lists against what 18.3 requires.
- **Zero warnings.** The build stays at zero analyzer and obsolete warnings.

### OpenAPI (the main port)

- Replace `ConfigureSwaggerOptions` and `TrackedUrlsOperationIdHandler` with Umbraco 18's mechanism:
  `AddBackOfficeOpenApiDocument(Constants.ApiName, ...)` with backoffice authentication, and an operation transformer
  for the IDs. Add the `InterceptorsNamespaces` csproj property this needs in a class library.
- **Kept identical:**
  - The document name `page-not-found-tracker-management-api`.
  - Operation IDs equal to the action method names, so the generated client's function names do not change.
  - `Backoffice-User` security on every operation, and only the package's operations in the document.
  - The routes.
- **Changed (accepted):**
  - The document URL moves from `/umbraco/swagger/<doc>/swagger.json` to Umbraco 18's location
    (`/umbraco/openapi/<doc>.json`).
  - The document is OpenAPI 3.1.
  - `openapi-ts.config.ts` and `npm run generate-client` point at the new URL.
- **Regenerating the client.** Regenerate it against a running V18 site, and commit only the real changes, as today.
  If OpenAPI 3.1 changes generated types (for example nullables), adjust the client code so behaviour is unchanged.
- **Test.** `OpenApiDocument_ContainsTheOperationIds` (and any test reading the swagger URL) moves to the new URL and
  asserts the same IDs and security.

### Redirect provider

- Switch `UmbracoRedirectProvider` (and the tests) from `Register`/`Delete(Guid)` to `RegisterWithStatus`/
  `DeleteWithStatus`.
- **Notification cancels the operation.** These can be cancelled through notifications. A cancelled or failed status
  becomes `RedirectResult.Failure` with a readable message (my call), and when replacing an existing redirect a failed
  delete stops before registering.
- **Verify on 18.** The facts recorded for 17.8 (route format, case-insensitive match, the `Delete(IRedirectUrl)`
  `InvalidCastException`) are re-verified on 18 by the existing `RedirectOrderingTests` and `UmbracoRedirectProviderTests`.

### Client

- `@umbraco-cms/backoffice` goes to `~18.3.0` (and `lit`, `@hey-api/openapi-ts` within the backoffice's peer ranges).
- `PnftPagedTableElementBase` stops passing `entityType`/`unique` through the entity-actions column `value`. The row's
  `UMB_ENTITY_CONTEXT` already carries them, which also prepares for 19.
- Re-check, in a running V18 site, every place CLAUDE.md flags "re-check on every Umbraco upgrade": the paged
  collection context overrides, the selection internals, the header `data-mark`s, the dashboard tab order (weights 5 and
  4), the single-versus-dropdown entity action rendering, and the condition behaviour. Where 18 differs, accept it and
  update the tests and docs (functional parity, see Goals).

### E2E

- Move from `@umbraco/playwright-testhelpers` 17.0.36 to `@umbraco-cms/acceptance-test-helpers` 18.3.x. Only the
  import should change; the API is the same.
- Re-check the `uui-pagination` texts, the document picker's shadow DOM path, and the row dropdown selectors against
  UUI 2. Update the specs where Umbraco 18 differs.
- CI runs E2E against `test-sites/Website-V18` (`single-site`, 44401).

### The V18 test site

- **Project.** `test-sites/Website-V18/Website-V18.csproj`:
  - `Umbraco.Cms` and `Umbraco.Cms.DevelopmentMode.Backoffice` 18.3.x, and `clean` 8.0.2.
  - `RootNamespace` `Website_V18`.
  - The same four project references as V17 (with the same comment on why).
  - `IsPackable=false`, and the same Razor settings.
  - It replaces `Website-V17` in the `.slnx`. The `Website-V17` folder stays on disk, unbuilt.
- **Files carried over from V17,** adapted only where Umbraco 18 or Clean 8 requires it:
  - `Program.cs`, with the `docs:begin program-pipeline` markers.
  - `TestSetup/McpApiUserComposer.cs`.
  - `appsettings.json` with `NotFoundPageDocumentTypeAlias` and the unattended install settings.
  - `_ViewImports.cshtml`, if Clean 8 still does not ship it.
- **`.gitignore`** gets the V18 equivalents of the V17 entries.
- **Launch profiles.** The same five profiles, ports, database file names, connection strings, admin and MCP API
  test-only credentials as V17 (`launchSettings.json`). Running V18 and V17 side by side is not needed (V17 cannot run
  on `develop`), and identical values keep the E2E `.env`, the docs and CLAUDE.md valid.
- **Scenario databases.** Built fresh per profile on Umbraco 18 + Clean 8 through the MCP servers, following the
  CLAUDE.md recipe:
  - **Content.** Two root sites "Site A"/"Site B" with port-qualified domains, and three cultures with culture-variant
    Home/About/Features and their URL names.
  - **Dictionary.** Translations for nl-NL/fr-FR.
  - **404 page.** An `Error` page per root.
  - **Finish.** WAL folded and runtime rows removed, then committed deliberately.
  - **Adapting the recipe.** Where Clean 8 differs (document type aliases such as `error`, `headerControls`, the
    `contentRows`/`articleList` structure, or whether an Error page exists), the recipe is adapted and the differences
    are written into CLAUDE.md. The 404 page must stay a published page of the type the test site's
    `NotFoundPageDocumentTypeAlias` names.
  - **SQL Server.** The `sql-server` profile again has no committed database.
- **MCP.** `.mcp.json` and `.vscode/mcp.json` move to `@umbraco-cms/mcp-dev@18` (both files together). Running the MCP
  servers needs Node ^24.22.1 locally. The maintainer upgrades Node on the development machine before the database
  rebuild starts. The plan waits for that at this step; the builder does not install system software.
- **Node.** CI moves from Node 24.13.1 to the current 24.x patch (24.22.1 or later), so CI, the client and the MCP
  tooling share one stated Node version (my call).

### Docs and CLAUDE.md

- **Which package fits which Umbraco.** `docs/README.md` owns the compatibility statement: package 17.x for Umbraco
  17.8 and later 17.x, package 18.x for Umbraco 18.3 and later 18.x, with a link to the 17 docs on `v17/main` (my call:
  the Marketplace listing's documentation link points at `develop`, which now describes 18). These link to it or state
  the 18 line:
  - `README.md`, `src/assets/readme.md` (which drops "Umbraco 18 is not supported yet")
  - `docs/getting-started.md` (requirements, and the sample path now `test-sites/Website-V18/Program.cs`)
  - `docs/extending/dashboard-actions.md` and `docs/troubleshooting.md` ("Umbraco 17" wording, re-checked against 18
    behaviour)
- **Other doc changes.** Any extension-point page whose contract changed (the OpenAPI document URL, if a page mentions
  it) is updated with its sample, as the docs rule requires. The three doc checks pass.
- **CLAUDE.md** on `develop` describes the 18 line:
  - versions and ranges, the branch model (also stating the v17 branches), the V18 test site and its rebuild recipe
  - the new OpenAPI setup and the client regeneration URL, the E2E helper, Node, MCP `@18`
  - every 17.8-specific fact that was re-verified or changed on 18
  - Facts that could not be re-verified keep their "verified on 17.8" wording rather than being silently restated as 18
    facts.

### Verification (definition of done)

- **Build and tests.** Zero-warning build; all unit tests; integration tests on SQLite and on SQL Server (LocalDB
  `pnft-test`, `PNFT_SQLSERVER_CONNECTION`, from PowerShell); Vitest; `check-samples`; the three doc checks;
  `check-pending-model-changes.ps1`.
- **Pack.** Pack plus `check-package.ps1`, verified in a fresh clone.
- **E2E.** The full suite against V18 `single-site` with `FlushInterval=00:00:01`.
- **Consumer check.** A minimal Umbraco 18.3 site under a short path, referencing the packed nupkg. The API routes
  answer 401 anonymously (not 404), the OpenAPI document and `entry-point.js` are served, and the dashboard works. The
  application-part discovery and the new OpenAPI registration both need this outside the test site.
- **Manual scenario checks** as done for 17, on the V18 profiles:
  - 404 page and file 404, and tracked rows, on all four SQLite profiles.
  - Redirects and blocking on `multi-site-aliases` and `multi-language`.
  - Tracking and blocking on `sql-server`.
  - `multi-site-hostnames` needs the hosts file. Check it if available, else record it as not checked, as for 17.
- **Recording.** Results are recorded in CLAUDE.md as before, including what was not checked.

## Left to the builder

- The exact Umbraco 18 OpenAPI API calls and how the operation-ID transformer is scoped to the package's document.
- How the generated client diff is handled, as long as behaviour and function names are unchanged.
- Adapting the MCP rebuild recipe to Clean 8's actual content.
- Splitting Part 2 into commits, and the order of the work inside the PR.
- Whether `ConfigureSwaggerOptions` becomes a new file or folds into the builder extension.

## Order

1. Part 1 (v17 branches and their PR), so the 17 line is safe before `develop` changes.
2. The maintainer creates the GitHub issue for the 18 work and gives its number. Then Part 2 starts on
   `feature/<issue>-umbraco-18`.
3. Releasing 18.0.0 (merging `develop` into `main` and running `release.yml`) is the maintainer's step after the PR.
