# Session State

**Last session:** 2026-12-13 (Milestone 4 closed; Milestone 7 "Production 1.0" started and designed; next: merge the PR, then `groom-milestone`)
**Repository:** `MarcelRoozekrans/Ariadne.NET`, public since 2026-11-03. `origin` is `MarcelRoozekrans/Ariadne.NET` in current clones; check `git remote -v` in an older clone. The old private repository `architecture-governance-engine` is frozen.
**Branch:** `chore/close-milestone-4`, from `main` ab70a6f (release 0.9.8), pushed, no PR yet. Holds: phases 4.8 and 4.9 completed, the 2026-12-13 re-audit, Milestone 4 completed, this file.

## Current Position

- **Milestone 4 — ArchUnitNET parity:** complete 2026-12-13. Phases 4.8 and 4.9 shipped together in #144 (0.9.6): #147 merged the 4.9 branch into the 4.8 branch, which #144 squash-merged into `main`. Re-audit PASS: `docs/superpowers/reviews/2026-12-13-milestone-4-audit.md`. Owner decisions 2026-12-13: criterion 3 amended to allow `out-of-scope` for any stated reason (covers the 8 regex rows, 2 assembly-qualified-name rows, PlantUML and `Exist`); criterion 8 (Daedalus) carried forward from the 2026-11-15 audit, not re-verified.
- **Releases since the last state update:** 0.9.3 to 0.9.8. 0.9.6 has 4.8 and 4.9; 0.9.7 bounds each git attempt in `sync`; 0.9.8 keeps Microsoft.Extensions on 10.0.x for net10.0 consumers.

## Next: groom Milestone 7 "Production 1.0"

Milestone 7 "Production 1.0" was started on 2026-12-13 on branch `chore/close-milestone-4`, together with closing Milestone 4. Design: `docs/superpowers/specs/2026-12-13-milestone-7-design.md`; MILESTONE.md and ROADMAP.md hold the DoD and nine pending phases, 7.1 to 7.9. Owner decisions in the brainstorm, 2026-12-13:

- Numbered 7 and inserted before the pending Milestones 5 (Agent surfaces) and 6 (Ecosystem), which keep their numbers. Phase 5.1 keeps only the npx package.
- The MCP server ships as `ariadne mcp` and `ariadne mcp --http` in the existing `Ariadne.NET.Cli` tool, with no sixth package.
- The contract files and API validation come first (7.1), then the public API trim (7.2): implementations go internal, code generation moves to `Result`.
- Extra scope beyond the first list: #36, #37, #110, #146 (pack format), #75, #67 (loading).
- #184 may stay open at 1.0 only when its cause is proven upstream, linked, and listed as a known issue on the upgrade page.
- ADR-265 is out of scope: Ariadne keeps no data.

Phase-scope questions for the owner are listed under "Open Questions" in the design.

## Open Decisions

- #36: may a child pack amend an inherited layer's `allowedDependencies`; should retargeting respect `locked`; should an empty retarget be rejected? Settled in the phase 7.3 design.
- An own YAML library: a separate, unscheduled project outside Ariadne (agreed 2026-10-31).

## Blockers

None.

## Recommended Next Step

After the PR for `chore/close-milestone-4` merges: run project-orchestration `groom-milestone` for Milestone 7, starting with phase 7.1. Or `start-next-phase` to design and build 7.1 attended.

Also out of date, outside the repo: the Outline product page for Ariadne.NET still says the latest release is v0.7.1 and Milestone 3 is active. Phase 7.9 updates it.
