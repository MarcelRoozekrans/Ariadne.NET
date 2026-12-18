# Milestone 4 re-audit — ArchUnitNET parity

**Date:** 2026-12-13
**Verdict:** PASS
**Audited at:** `main` ab70a6f, release 0.9.8 on nuget.org
**Previous audit:** `docs/superpowers/reviews/2026-11-15-milestone-4-audit.md`, FAIL on criterion 3 (nine `deferred` type-level rows, #95 and #96)

## Criteria

The criteria are the Definition of Done in `docs/planning/MILESTONE.md`, with criterion 8 as the owner amended it on 2026-11-14 and criterion 3 as the owner amended it on 2026-12-13.

| # | Criterion | Result | Evidence |
|---|---|---|---|
| 1 | All planned phases complete | PASS | Phases 4.1 to 4.9 are complete in ROADMAP.md and MILESTONE.md. The gap phases 4.8 and 4.9 shipped together: the 4.9 branch was merged into the 4.8 branch as #147, and #144 squash-merged that branch into `main` as 8ecb82f, released in 0.9.6. Both plans have every task box ticked; the only `- [ ]` left in each is the checkbox-syntax note in its header. |
| 2 | All tests passing | PASS | CI on `main` ab70a6f is green: `build` on ubuntu and windows, `aot-smoke`, `pack-validate`, `fail-the-build`, `codecov-upload`, and every `baseline` job (gitleaks, CodeQL, semgrep, trivy, nuget-audit, product-line). Not re-run locally: one integration suite at a time on the shared VM, and CI covers both platforms. |
| 3 | The parity catalogue lists every type-level and slice kind of the pinned ArchUnitNET version, each with its equivalent or marked deferred (member level) or out of scope, with the reason | PASS (as amended) | `docs-site/docs/archunitnet-parity.md`, pinned at `TngTech.ArchUnitNET` 0.13.5 (the version `tests/Ariadne.NET.Parity.Tests` references) and checked by `CatalogueConsistencyTests`. The nine rows from #95 and #96 now read `covered` or `divergence`. The only `deferred` rows are member level and link #94. 17 rows are `out-of-scope`, each with its reason: custom predicates (2) and boolean combinators (3), as the milestone design states, and regex `*Matching` selectors (8, globs instead), assembly-qualified names (2, `assemblies` plus `types`), `AdhereToPlantUmlDiagram` (1, YAML instead of diagrams) and `Exist` (1, every rule already fails as `VacuousRule`). The original criterion allowed out of scope for custom predicates only, and the 2026-11-15 audit missed the twelve rows outside that. The owner amended the criterion on 2026-12-13 to allow any stated reason rather than add gap phases. |
| 4 | Clean and broken variants for every in-scope entry, both tools agree except for catalogued `Divergences`, `KnownGaps` holds no type-level or slice entry, every `Divergences` entry is in the catalogue | PASS | `KnownGaps.Entries` is empty (`tests/Ariadne.NET.Parity.Tests/KnownGaps.cs:10`). 4.8 and 4.9 added parity cases for their rows with fixtures under `tests/fixtures/archunit-parity`. `CatalogueConsistencyTests` enforces that every `Divergences` entry is in the catalogue. |
| 5 | Packs express naming pattern, base type, attribute, sealed, abstract, static, nested and slice rules; the pack JSON Schema and its conformance tests cover them | PASS | As in the previous audit, plus `attributeArguments` and `onlyAttributes` (4.8) and `dependsOn` and `onlyDependsOn` (4.9) in `docs-site/static/schema/pack.schema.json` with `PackSchema` cases. |
| 6 | `modular-monolith` forbids one module from depending on another's internals, a fixture proves it, #32 closed | PASS | Unchanged since the previous audit; #32 is closed. |
| 7 | A migration guide maps each ArchUnitNET construct to pack YAML with Daedalus as the worked example | PASS | `docs-site/docs/migrating-from-archunitnet.md`, checked by `MigrationGuideSnippetTests` and `MigrationGuideTests`. |
| 8 | Daedalus `main` references no ArchUnitNET package; its CI checks an Ariadne pack through `Ariadne.NET.Testing`; the only C# architecture tests left are the three named | PASS, carried forward | Verified at Daedalus.NET 423bba73 in the 2026-11-15 audit. Not re-verified: this session could not read the Daedalus repository. The owner chose on 2026-12-13 to carry the result forward. |
| 9 | Member-level rule kinds are filed as one issue | PASS | #94 "ArchUnitNET member-level rule kinds", open. |

## Pre-push reviews

No `docs/pre-push-review-*.md` report exists. Warning, not a failure, as in the previous audits: CodeRabbit reviewed #144 and #147, and the unattended run reviewed each task.

## Release check

`docs/planning/CONVENTIONS.md` says `Milestone completion tags a release: no`; release-please owns tagging, so the criterion is skipped.

## Gaps

None.

## Open follow-ups, not blocking

- #94: member-level ArchUnitNET kinds, deferred as the criterion allows.
- #132: build warnings from `Microsoft.Build.Framework` and `Microsoft.NET.StringTools` 18.12.2.
- Regex selectors stay out of scope; if a consumer asks for them, they are a new feature, not a parity gap.
