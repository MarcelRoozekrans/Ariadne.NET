# Milestone 7: Production 1.0

**Status:** active
**Started:** 2026-12-13

## Goal

Ariadne.NET 1.0.0 is a release other products of the line can depend on. It meets the product-line standards (ADR-251, 252, 221, 222, 262), every breaking change it still needs lands before the release, loading a solution is reliable on Linux and Windows with the .NET 10 and 11 SDKs, and the MCP server ships inside the `ariadne` dotnet tool as `ariadne mcp` and `ariadne mcp --http`. After 1.0.0, the pack format (schema 2), the CLI, the JSON report (schema 1), the SARIF output, the MCP tool list and the public API of the five packages change only through a major release, and CI catches an accidental break. Numbered 7 and inserted before the pending Milestones 5 and 6, which keep their numbers. See `docs/superpowers/specs/2026-12-13-milestone-7-design.md`.

## Definition of Done

- [ ] All planned phases complete
- [ ] All tests passing on ubuntu and windows with the .NET 10 and 11 SDKs, and the build has zero warnings without any `NoWarn` added for #132
- [ ] `docs/contract/` holds `public-api.<package>.cs` for each of the five packages, `mcp-tools.json`, `cli.txt` and a generated `README.md`; a CI job regenerates them and fails when they differ from the committed files (ADR-262)
- [ ] `dotnet pack` runs package validation for each package against its last release on nuget.org with `ApiCompatEnableRuleCannotChangeParameterName`, and a CI check fails when a suppression file gains an entry without a breaking-change marker in the PR (ADR-252, #162)
- [ ] A CI check compares the regenerated `cli.txt` and `mcp-tools.json` with the files at the last release tag and fails on a removed or changed command, option, exit code, tool or tool parameter unless the PR carries a breaking-change marker (`!` or `BREAKING CHANGE:`); until 1.0.0 is released the baseline is generated from 0.9.8, after that it is 1.0.0
- [ ] CI checks the pack format, the JSON report (schema 1) and the SARIF output against the last release: packs and reports kept as fixtures from the release still load and still match, and an incompatible change fails unless the PR carries a breaking-change marker (phase 7.3 owns the pack format, phase 7.4 the reports)
- [ ] `ariadne mcp --http` listens on loopback only by default; listening on any other address needs an explicit option and an access token, and a test proves a request without the token is refused
- [ ] `ariadne mcp` serves the MCP tools and resources over stdio and `ariadne mcp --http` over HTTP from the installed tool; `pack-validate` installs the tool from the local feed and lists the tools over stdio; tools and resources are registered explicitly, with no `WithToolsFromAssembly` or `WithResourcesFromAssembly` left (ADR-221, ADR-222, #200)
- [ ] `docs/adr/` holds the product's Native AOT position (#200)
- [ ] The libraries and the tool target net10.0 and net11.0, with runtime package references per target framework (ADR-251 as amended 2026-12-13, #196)
- [ ] No public type in the five packages is a concrete implementation that callers only reach through an interface and DI, unless the phase 7.2 design names it as deliberate API; code generation returns `Result<T, AriadneError>` and AGENTS.md no longer says it is non-Result
- [ ] Issues #36, #37, #65, #67, #70, #71, #75, #110, #132, #146, #161, #162, #184, #196 and #200 are closed, each by a merged fix or by a recorded owner decision in the phase design; #184 may stay open only if the phase 7.6 design proves the cause upstream, the upstream issue is linked from #184, and the upgrade page lists it as a known issue
- [ ] The docs site has an "Upgrading to 1.0" page listing every breaking change since 0.9.8, API or not (pack loading, exit codes, report output, telemetry names), each with what the user sees and the fix; each phase that breaks something adds its entry in its own PR, and every suppression entry and contract diff has one
- [ ] Release 1.0.0 is published by release-please and all five packages are on nuget.org at 1.0.0; the Outline product page for Ariadne.NET lists the capabilities and the current release (ADR-262)

## Phases

1. Phase 7.1 — Interaction contract and API validation [pending]
2. Phase 7.2 — Public API surface [pending]
3. Phase 7.3 — Pack format freeze [pending]
4. Phase 7.4 — CLI and report contract [pending]
5. Phase 7.5 — MCP server in the tool [pending]
6. Phase 7.6 — Load reliability [pending]
7. Phase 7.7 — net11.0 target [pending]
8. Phase 7.8 — Telemetry conventions [pending]
9. Phase 7.9 — Release 1.0.0 [pending]

## Audit History

| Date | Verdict | Gaps |
|---|---|---|
