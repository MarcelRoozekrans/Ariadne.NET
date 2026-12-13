# Session State

**Last session:** 2026-12-13 (Milestone 4 closed after a passing re-audit; next: `new-milestone` for "Production 1.0")
**Repository:** `MarcelRoozekrans/Ariadne.NET`, public since 2026-11-03. `origin` is `MarcelRoozekrans/Ariadne.NET` in current clones; check `git remote -v` in an older clone. The old private repository `architecture-governance-engine` is frozen.
**Branch:** `chore/close-milestone-4`, from `main` ab70a6f (release 0.9.8), pushed, no PR yet. Holds: phases 4.8 and 4.9 completed, the 2026-12-13 re-audit, Milestone 4 completed, this file.

## Current Position

- **Milestone 4 — ArchUnitNET parity:** complete 2026-12-13. Phases 4.8 and 4.9 shipped together in #144 (0.9.6): #147 merged the 4.9 branch into the 4.8 branch, which #144 squash-merged into `main`. Re-audit PASS: `docs/superpowers/reviews/2026-12-13-milestone-4-audit.md`. Owner decisions 2026-12-13: criterion 3 amended to allow `out-of-scope` for any stated reason (covers the 8 regex rows, 2 assembly-qualified-name rows, PlantUML and `Exist`); criterion 8 (Daedalus) carried forward from the 2026-11-15 audit, not re-verified.
- **Releases since the last state update:** 0.9.3 to 0.9.8. 0.9.6 has 4.8 and 4.9; 0.9.7 bounds each git attempt in `sync`; 0.9.8 keeps Microsoft.Extensions on 10.0.x for net10.0 consumers.

## Next: Milestone 5 "Production 1.0"

The owner asked on 2026-12-13 to make Ariadne.NET ready for production. The standard is the product-line ADRs in Outline (no Ariadne-specific 1.0 page exists). Owner decisions 2026-12-13:

- **Shape:** a new milestone "Production 1.0" that ends with releasing 1.0.0 (release-please: a `Release-As: 1.0.0` footer or manifest bump, see `RELEASING.md`).
- **Scope, product-line conformance:**
  - #162 package validation against the last release per package, `ApiCompatEnableRuleCannotChangeParameterName`, suppression-needs-breaking-marker check (ADR-252; Rag.NET is the template).
  - ADR-262 interaction contract in `docs/contract/`: `public-api.<package>.cs` per package (PublicApiGenerator), `mcp-tools.json` (`tools/list`), `cli.txt` (help output), generated `README.md`, CI fails when stale. No issue filed yet.
  - #196 net11.0 next to net10.0 with per-TFM runtime package references (ADR-251, amended 2026-12-13: the dotnet tool targets both too).
  - #200 Native AOT position as a product ADR in `docs/adr/`, explicit MCP tool and resource registration instead of `WithToolsFromAssembly` (ADR-222, ADR-221).
  - #161 telemetry naming per the product-line conventions.
- **Scope, reliability:** #184 (Windows BuildHost hangs), #132 (build warnings), #65 (target-side vacuity), #70 (usage errors exit 1, same as violations), #71 (SARIF results without location invisible in code scanning).
- **Scope, MCP server:** package it as part of 1.0 (owner chose this over leaving it in the old Milestone 5). Today the README says it runs from a clone.
- **Out of scope for 1.0:** ADR-265 (query API, Blazor components) applies to products with a server part that keeps data; Ariadne keeps none. Say so in the milestone design.

**Roadmap placement, open for the brainstorm:** the pending "Milestone 5: Agent surfaces" has phase 5.1 "MCP server on engine v2", which overlaps the MCP packaging. Proposal: "Production 1.0" becomes Milestone 5, Agent surfaces becomes 6 and Ecosystem 7, and the MCP packaging part of 5.1 moves into 1.0. Confirm with the owner in the brainstorm.

## Open Decisions

- Roadmap placement of the 1.0 milestone (above).
- #36: may a child pack amend an inherited layer's `allowedDependencies`; should retargeting respect `locked`; should an empty retarget be rejected?
- An own YAML library: a separate, unscheduled project outside Ariadne (agreed 2026-10-31).

## Blockers

None.

## Recommended Next Step

On branch `chore/close-milestone-4`: run project-orchestration `new-milestone` for "Production 1.0". Brainstorm at milestone scope with the scope above as input, write `docs/superpowers/specs/2026-12-13-milestone-5-design.md` (or the date of the session), then MILESTONE.md and ROADMAP.md. Then open one PR for the branch (closing M4 and starting the new milestone), and offer `groom-milestone`.

Also out of date, outside the repo: the Outline product page for Ariadne.NET still says the latest release is v0.7.1 and Milestone 3 is active.
