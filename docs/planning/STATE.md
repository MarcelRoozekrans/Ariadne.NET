# Session State

**Last session:** 2026-12-13 (Milestone 4 closed; Production 1.0 designed as Milestone 7, to run after 5 and 6; next: `new-milestone` for Milestone 5 Agent surfaces)
**Repository:** `MarcelRoozekrans/Ariadne.NET`, public since 2026-11-03. `origin` is `MarcelRoozekrans/Ariadne.NET` in current clones; check `git remote -v` in an older clone. The old private repository `architecture-governance-engine` is frozen.
**Branch:** `chore/close-milestone-4`, from `main` ab70a6f (release 0.9.8), pushed, no PR yet. Holds: phases 4.8 and 4.9 completed, the 2026-12-13 re-audit, Milestone 4 completed, this file.

## Current Position

- **Milestone 4 — ArchUnitNET parity:** complete 2026-12-13. Phases 4.8 and 4.9 shipped together in #144 (0.9.6): #147 merged the 4.9 branch into the 4.8 branch, which #144 squash-merged into `main`. Re-audit PASS: `docs/superpowers/reviews/2026-12-13-milestone-4-audit.md`. Owner decisions 2026-12-13: criterion 3 amended to allow `out-of-scope` for any stated reason (covers the 8 regex rows, 2 assembly-qualified-name rows, PlantUML and `Exist`); criterion 8 (Daedalus) carried forward from the 2026-11-15 audit, not re-verified.
- **Releases since the last state update:** 0.9.3 to 0.9.8. 0.9.6 has 4.8 and 4.9; 0.9.7 bounds each git attempt in `sync`; 0.9.8 keeps Microsoft.Extensions on 10.0.x for net10.0 consumers.

## Next: new-milestone for Milestone 5 "Agent surfaces"

On 2026-12-13 the owner asked for a "Production 1.0" milestone and agreed its scope in a brainstorm: `docs/superpowers/specs/2026-12-13-milestone-7-design.md`. After reviewing it, the owner decided to build **Milestone 5 Agent surfaces first**, then Milestone 6 Ecosystem, and **Production 1.0 last as Milestone 7** (pending, no renumbering). ROADMAP.md holds all three; MILESTONE.md still describes the completed Milestone 4 until `new-milestone` replaces it.

Decisions that carry into Milestone 5, owner 2026-12-13:

- Phase 5.1 "MCP server in the tool": the MCP server ships as `ariadne mcp` (stdio) and `ariadne mcp --http` in the existing `Ariadne.NET.Cli` tool, no sixth package, plus the npx package. Tools and resources are registered explicitly, and the Native AOT position becomes an ADR in `docs/adr/` (#200, ADR-221, ADR-222). The HTTP transport listens on loopback by default and needs an access token on any other address (added in review of PR #203; today's HTTP host has no authentication).
- Open for the 5.1 design: how the token is supplied; whether `Ariadne.NET.Mcp` and `Ariadne.NET.Mcp.Http` stay as projects the CLI references or merge into it.
- Milestone 5 was only planned at roadmap level (2026-10-30): run the milestone-scope brainstorm before activating it. Phase 5.6 (agent hooks) is already complete.

Milestone 7 keeps its owner decisions in its design (contract first, public API trim, extra scope #36, #37, #110, #146, #75, #67, the #184 exception). `new-milestone` re-checks that design against what Milestones 5 and 6 shipped before Milestone 7 starts.

## Open Decisions

- #36: may a child pack amend an inherited layer's `allowedDependencies`; should retargeting respect `locked`; should an empty retarget be rejected? Settled in the phase 7.3 design (Milestone 7).
- An own YAML library: a separate, unscheduled project outside Ariadne (agreed 2026-10-31).

## Blockers

None.

## Recommended Next Step

After PR #203 merges: run project-orchestration `new-milestone` for Milestone 5 "Agent surfaces", brainstorming it at milestone scope with the owner, using its roadmap block and the decisions above as input. Then `groom-milestone`, starting with phase 5.1.

Also out of date, outside the repo: the Outline product page for Ariadne.NET still says the latest release is v0.7.1 and Milestone 3 is active.
