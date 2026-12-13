# Milestone 7 Design — Production 1.0

**Date:** 2026-12-13
**Milestone:** 7
**Stage:** milestone (one milestone, multiple phases)

## Goal

Ariadne.NET 1.0.0 is a release other products of the line can depend on. It meets the product-line standards (the ADRs in Outline; no Ariadne-specific 1.0 page exists), every breaking change it still needs lands before the release, loading a solution is reliable on Linux and Windows with the .NET 10 and 11 SDKs, and the MCP server ships inside the `ariadne` dotnet tool instead of running from a clone. After 1.0.0, the pack format (schema 2), the CLI's commands, options and exit codes, the JSON report (schema 1), the SARIF output, the MCP tool list and the public API of the five packages change only through a major release, and CI catches an accidental break.

**Why now:** the owner asked on 2026-12-13 to make Ariadne ready for production. Milestone 4 closed the ArchUnitNET parity work, Daedalus already depends on Ariadne, and the product line now has standards (ADR-251, 252, 221, 222, 262) that Ariadne does not meet yet.

### Placement in the roadmap

The milestone is numbered 7 and inserted before the pending Milestones 5 (Agent surfaces) and 6 (Ecosystem), which keep their numbers and stay pending (owner, 2026-12-13: insert without renumbering). Milestone 7 is the active one. Packaging the MCP server as a dotnet tool moves out of phase 5.1 into this milestone; phase 5.1 keeps only the npx package.

### Owner decisions, 2026-12-13

- The milestone ends by releasing 1.0.0 through release-please (`Release-As: 1.0.0`, see `RELEASING.md`).
- The MCP server ships as `ariadne mcp` (stdio) and `ariadne mcp --http` (the HTTP transport, at `/mcp`) in the existing `Ariadne.NET.Cli` tool. No sixth package, no npx wrapper in 1.0.
- The interaction contract and API validation come first, so every later phase shows its public changes in the contract diff and every intentional public API break carries a suppression with a breaking marker.
- Beyond the scope in STATE.md, 1.0 also takes in #36, #37, #110, #146 (pack format, before it freezes), #75 and #67 (loading).
- 1.0 trims the public API first: implementations go internal where callers only need the interface and DI, and code generation moves to `Result<T, AriadneError>`, so everything left public is a deliberate promise.
- #184 may stay open at 1.0 only if its root cause is proven to be upstream, an upstream issue is filed and linked, and the upgrade page lists it as a known issue. No retry or timeout that hides it.

### Added in review of PR #203

Not owner decisions; filled in so the goal's promise is enforceable: a check of `cli.txt` and `mcp-tools.json` against the last release, released-format fixtures for packs and reports, an upgrade-page entry per break in the PR that makes it, and a loopback-by-default, token-protected HTTP transport.

### Approaches considered

- **Where the contract and API validation go.** First (chosen): every later phase shows its public changes in the contract diff and every public API break carries a suppression with a breaking marker, at the cost of regenerating the files in each phase. Last, right before the release: less churn, but nothing checks the breaks on the way and they are collected only at the end. Contract first with the API baseline only after the breaks: visible diffs, but no record of each 1.0 break in a suppression file.
- **How the MCP server ships.** An `ariadne mcp` subcommand in the existing tool (chosen): one install, one version, the same model as `ariadne hook`. A separate `Ariadne.NET.Mcp` tool, like roslyn-codelens: a sixth package with its own validation and contract. The subcommand plus an npx wrapper: adds an npm publish to the release; left for phase 5.1.
- **The HTTP host.** `ariadne mcp --http` (chosen) over leaving it run-from-clone or deleting it.
- **Roadmap placement.** Inserted as Milestone 7 without renumbering (chosen) over renumbering Agent surfaces and Ecosystem to 6 and 7.

## Definition of Done

- [ ] All planned phases complete
- [ ] All tests passing on ubuntu and windows with the .NET 10 and 11 SDKs, and the build has zero warnings without any `NoWarn` added for #132
- [ ] `docs/contract/` holds `public-api.<package>.cs` for each of the five packages, `mcp-tools.json`, `cli.txt` and a generated `README.md`; a CI job regenerates them and fails when they differ from the committed files (ADR-262)
- [ ] `dotnet pack` runs package validation for each package against its last release on nuget.org with `ApiCompatEnableRuleCannotChangeParameterName`, and a CI check fails when a suppression file gains an entry without a breaking-change marker in the PR (ADR-252, #162)
- [ ] A CI check compares the regenerated `cli.txt` and `mcp-tools.json` with the files at the last release tag and fails on a removed or changed command, option, exit code, tool or tool parameter unless the PR carries a breaking-change marker (`!` or `BREAKING CHANGE:`); until 1.0.0 is released the baseline is generated from 0.9.8, after that it is 1.0.0
- [ ] CI checks the pack format, the JSON report (schema 1) and the SARIF output against the last release: packs and reports kept as fixtures from the release still load and still match, and an incompatible change fails unless the PR carries a breaking-change marker (phase 7.3 owns the pack format, phase 7.4 the reports)
- [ ] `ariadne mcp --http` listens on loopback only by default; listening on any other address needs an explicit option and an access token, and a test proves a request without the token is refused
- [ ] `ariadne mcp` serves the MCP tools and resources over stdio and `ariadne mcp --http` over HTTP from the installed tool; `pack-validate` installs the tool from the local feed and lists the tools over stdio; tools and resources are registered explicitly, the HTTP transport on loopback by default and behind an access token elsewhere, with no `WithToolsFromAssembly` or `WithResourcesFromAssembly` left (ADR-221, ADR-222, #200)
- [ ] `docs/adr/` holds the product's Native AOT position (#200)
- [ ] The libraries and the tool target net10.0 and net11.0, with runtime package references per target framework (ADR-251 as amended 2026-12-13, #196)
- [ ] Issues #36, #37, #65, #67, #70, #71, #75, #110, #132, #146, #161, #162, #184, #196 and #200 are closed, each by a merged fix, or by a recorded decision the owner made in the phase design. One exception: #184 may stay open if the phase 7.6 design proves the cause upstream, the upstream issue is linked from #184, and the upgrade page lists it as a known issue
- [ ] No public type in the five packages is a concrete implementation that callers only reach through an interface and DI, unless the phase 7.2 design names it as deliberate API; code generation returns `Result<T, AriadneError>` and AGENTS.md no longer says it is non-Result
- [ ] The docs site has an "Upgrading to 1.0" page listing every breaking change since 0.9.8, API or not (pack loading, exit codes, report output, telemetry names), each with what the user sees and the fix; each phase that breaks something adds its entry in its own PR, and every suppression entry and contract diff has one
- [ ] Release 1.0.0 is published by release-please and all five packages are on nuget.org at 1.0.0; the Outline product page for Ariadne.NET lists the capabilities and the current release (ADR-262)

No "release tagged in git" criterion: `CONVENTIONS.md` says milestone completion does not tag, release-please does.

## Phases

1. **Phase 7.1: Interaction contract and API validation** — `Surface: Infra`
   - **Goal:** Generate `docs/contract/` (public API per package with PublicApiGenerator, `mcp-tools.json` from `tools/list`, `cli.txt` from the help output, a README) with a CI staleness check, and turn on package validation against the last release with the parameter-name rule and the suppression-marker check, plus a check of `cli.txt` and `mcp-tools.json` against the last release, and start the "Upgrading to 1.0" page that later phases add to (#162, ADR-262, ADR-252; Rag.NET is the template).
2. **Phase 7.2: Public API surface** — `Surface: Refactor`
   - **Goal:** Make public implementation types internal where callers only need the interface and DI, move code generation to `Result<T, AriadneError>`, and record in the phase design which types stay public as the 1.0 promise.
3. **Phase 7.3: Pack format freeze** — `Surface: Backend`
   - **Goal:** Settle the pack format's open semantics before it freezes: child-pack amendments, `locked` and empty retargets (#36), loader messages, duplicate roles and file size (#37), glob checks for packs built in code (#110), the loader and schema agreeing on empty selector lists (#146), and target-side vacuity (#65), and add the CI check that packs kept as fixtures from the last release still load.
4. **Phase 7.4: CLI and report contract** — `Surface: Backend`
   - **Goal:** A usage error gets its own exit code, separate from violations (#70), and a SARIF result without a source location still shows in GitHub code scanning (#71), and CI checks the JSON report and SARIF output against fixtures from the last release.
5. **Phase 7.5: MCP server in the tool** — `Surface: Backend`
   - **Goal:** `ariadne mcp` and `ariadne mcp --http` serve the MCP tools and resources from the installed tool, registered explicitly, the HTTP transport on loopback by default and behind an access token elsewhere, and the product's Native AOT position is an ADR in `docs/adr/` (#200).
6. **Phase 7.6: Load reliability** — `Surface: Backend`
   - **Goal:** Loading a solution does not hang on Windows (#184), works next to a side-by-side .NET 11 SDK (#75), reports a missing build host as an error instead of throwing (#67), and builds without the 13 MSBuild warnings (#132).
7. **Phase 7.7: net11.0 target** — `Surface: Infra`
   - **Goal:** The libraries and the tool target net10.0 and net11.0 with runtime package references per target framework (#196, ADR-251).
8. **Phase 7.8: Telemetry conventions** — `Surface: Backend`
   - **Goal:** Activity source, span, metric and attribute names follow the product-line telemetry conventions (#161).
9. **Phase 7.9: Release 1.0.0** — `Surface: Docs`
   - **Goal:** The "Upgrading to 1.0" page, README and docs site describe 1.0 (installing `ariadne mcp` among them), the Outline product page is current, and release-please releases 1.0.0.

### Ordering

- 7.1 comes first (owner's choice), so every later phase regenerates the contract and its PR shows what it changes in the public surface. Each intentional break in 7.2 to 7.8 carries a breaking marker in its PR, adds a suppression entry when it breaks the public API or a contract diff when it changes a contract file, and always adds its entry on the "Upgrading to 1.0" page in the same PR, including breaks no API or contract file shows, such as a pack that no longer loads; 7.9 reviews the page against the suppressions and diffs.
- Until 1.0.0 is released, package validation compares against 0.9.8 and the suppression files grow with each break. Once 1.0.0 is on nuget.org, the baseline moves to 1.0.0 and the suppression files are emptied, in the release PR's follow-up (my call: ADR-252 says the last release is the baseline).
- The freeze starts at the release, not at 7.1: `cli.txt`, `mcp-tools.json` and the public API files may change in any phase before 7.9, and each change is visible in its PR.
- 7.2 comes right after 7.1: it is the largest break and the other phases then change a surface that is already trimmed.
- 7.7 builds on 7.6: #75 breaks loading next to a .NET 11 SDK, and adding net11.0 before fixing it ships a known break.
- 7.5 regenerates `mcp-tools.json` and `cli.txt`; 7.1 produces `mcp-tools.json` from the current server project, so 7.5 only moves where it comes from.
- 7.3, 7.4, 7.5, 7.6 and 7.8 do not depend on each other and can be built in any order after 7.2.
- 7.9 comes last.

## Dependencies on Prior Milestones

- Milestone 3: the testing package, the tool, the JSON and SARIF reports and the `pack-validate` and `fail-the-build` CI jobs, all of which 1.0 freezes or extends.
- Milestone 4: the type-level conditions and slices, now part of the pack format being frozen.
- Phase 5.6: `ariadne hook`, the model for hosting an agent surface inside the tool.

## External Constraints

- The product-line ADRs in Outline: ADR-251 (target frameworks, amended 2026-12-13 so the dotnet tool targets both), ADR-252 (package validation), ADR-221 and ADR-222 (MCP registration and AOT), ADR-262 (interaction contract and the product page). Rag.NET is the reference implementation for ADR-252.
- ADR-265 (query API and Blazor components) is out of scope: it applies to products with a server part that keeps data, and Ariadne keeps none.
- The .NET 11 SDK and the Roslyn version Ariadne ships: the newest SDK's Razor generator can outrun the shipped Roslyn (see `AnalyzerLoadCheck`), and #75 shows the SDK can break loading too.
- Package validation needs a published baseline: 0.9.8 is the last release for all five packages.

## Risk Areas

| Risk | Impact | Mitigation |
|---|---|---|
| #184 is intermittent and Windows-only | 7.6 cannot prove a fix with one green run | The phase design sets a repeat count for the Windows job, such as a loop over the load tests, and records the before and after rates; an upstream cause follows the owner's exception above |
| Trimming the public API in 7.2 breaks a consumer that builds the engine without DI | Daedalus or another product stops compiling | The phase design checks the known consumers (Daedalus, roslyn-codelens plans) for direct construction before making a type internal |
| A pack-format decision in 7.3 rejects packs that pass today | Daedalus and other consumers break on upgrade | Each change lands on the upgrade page with the error message the user sees and the fix; Daedalus's pack is checked against the 7.3 build before merge |
| `ariadne mcp --http` reachable from the network without authentication | A peer can run `validate_source` on any readable solution and read its architecture report | Loopback by default; any other address needs an explicit option and an access token (DoD) |
| Folding the HTTP host into the tool pulls ASP.NET Core into the dotnet tool | Bigger package; the tool's framework reference changes | Use the shared framework reference (`Microsoft.AspNetCore.App`), which the SDK the tool needs already has; measure the package size in 7.5 |
| The contract and suppression files make every later PR noisier | Review fatigue; stale files block CI | One regenerate command documented in AGENTS.md; CI prints it on failure |

## Open Questions

None at milestone scope. Phase-scope questions for the owner, settled in each phase's design:

- 7.2: which types stay public as deliberate API.
- 7.3: the #36 semantics (may a child amend an inherited layer's `allowedDependencies`, does retargeting respect `locked`, is an empty retarget rejected) and whether target-side vacuity (#65) becomes the default or stays behind `requireTarget`.
- 7.4: the new exit code for usage errors.
- 7.5: how the access token for a non-loopback `--http` binding is supplied (option, environment variable or file).
- 7.5: whether `Ariadne.NET.Mcp` and `Ariadne.NET.Mcp.Http` remain as projects (libraries the CLI references) or merge into the CLI, and what happens to their `dotnet run` entry points.
- 7.8: whether the source name `Ariadne.NET` and the span names change, which is a break for anyone filtering on them.
