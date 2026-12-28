# Good first issues

These are starter tasks for new contributors. They are not GitHub issues yet. Read
[CONTRIBUTING.md](../../CONTRIBUTING.md) first, including the note on license status.

## 1. Reject references from `src/` to projects outside `src/`

`ReferenceGraph.Build` skips a `ProjectReference` whose target is not under `src/`. A production project that
references a test project could therefore go unnoticed.

- **Scope:** `tests/OpsMind.ArchitectureTests/`. No production code changes.
- **Done when:**
  - A test fails if any project under `src/` references a project outside `src/`, and its message names both projects.
  - The check is proven against a synthetic violation, not only against the current clean solution.
  - All tests pass in Debug and Release.
- **Depends on:** nothing.

## 2. Make `eng/env.ps1` work on Linux and macOS

The script assumes Windows: it reads `USERPROFILE` and compares drive letters.

- **Scope:** `eng/env.ps1` and the setup section of `CONTRIBUTING.md`.
- **Done when:**
  - Dot-sourcing the script in PowerShell 7 on Linux or macOS finishes without errors and redirects caches to `.cache/`.
  - The solution builds and tests pass in that session.
  - Windows PowerShell 5.1 behaves as before, and the script still stops if a location falls outside the repository's drive.
- **Depends on:** nothing.

## 3. Write an English roadmap overview

The [roadmap](../progress/roadmap.md) is in Turkish, so many readers cannot follow it.

- **Scope:** one new page, `docs/roadmap-overview.md`, and its link in `README.md`.
- **Done when:**
  - The page describes the v0.1.0 demo and each milestone in one or two sentences.
  - It links to the Turkish roadmap as the source of truth, and does not repeat statuses that would go out of date.
  - It adds no dates or promises that the roadmap does not contain.
- **Depends on:** nothing.

## 4. Add a synthetic incident scenario for Incident Replay

More scenarios make the replay demo more useful and test the rule that analysis never uses later evidence.

- **Scope:** one scenario in the format that the Incidents module defines, plus its tests.
- **Done when:**
  - The timeline includes misleading early evidence and a decisive piece of evidence that arrives later.
  - A test shows that analysis before the decisive evidence does not refer to it.
  - All names, hosts and addresses are invented or reserved for documentation.
- **Depends on:** the Incidents module (roadmap item D2).

## 5. Create a synthetic document set for ingestion tests

Document ingestion (M4) needs small, predictable input files.

- **Scope:** two Markdown runbooks and two log files, with a short index that describes them. No ingestion code.
- **Done when:**
  - Each file is under 50 KB and covers a different IT operations topic.
  - The index lists three questions per runbook and the section that answers each one.
  - One log file includes multi-line entries and non-ASCII text.
  - The files contain no real data and no text copied from other sources.
- **Depends on:** agreement in an issue on where the files should live.
