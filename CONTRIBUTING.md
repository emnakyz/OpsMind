# Contributing to OpsMind

OpsMind is at an early stage and its structure still changes often. Please open an issue before you start on
anything larger than a small fix, so we can agree on the scope.

**License status:** the project has no license yet, so the terms for outside code contributions are not
settled. Issues and design feedback are welcome. Please ask in an issue before you write code for a pull request.

## Setup

1. Install a .NET 10 SDK from the 10.0.4xx band, version 10.0.401 or later (see `global.json`).
2. From the repository root, build and test:

   ```shell
   dotnet build OpsMind.slnx
   dotnet test --solution OpsMind.slnx
   ```

3. For the web client, install Node.js 20.19 or 22.12 and later, then build it into the API host and run the
   end-to-end tests. They use an installed Microsoft Edge and start the API themselves:

   ```shell
   cd web
   npm ci
   npm run build
   npm run test:e2e
   ```

   `npm run dev` serves the client with live reload while the API runs separately.

Optional, on Windows: `eng/env.ps1` keeps NuGet, .NET CLI, npm and temporary files in the git-ignored `.cache/`
folder and turns off .NET CLI and test platform telemetry. It affects only the current PowerShell session:

```powershell
. ./eng/env.ps1
```

## Branches and commits

- Create a short-lived branch from `main` and open a pull request against `main`.
- Keep each pull request to one topic.
- Write commit messages in English, using [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/)
  with one of these types: `feat`, `fix`, `docs`, `test`, `refactor`, `build`, `chore`.
  Example: `docs: add project roadmap`.
- Use a single subject line without trailers such as `Co-authored-by`.
- Add user-visible changes to the Unreleased section of [CHANGELOG.md](CHANGELOG.md).

## Tests

- A code change is complete when the build has no warnings and all tests pass. Warnings are treated as errors.
- New behavior needs a test. A bug fix needs a test that fails without the fix.
- Do not skip tests, weaken assertions or suppress NuGet audit codes (`NU1900` to `NU1905`) to get a passing build.

## Module boundaries

- Each module is one project named `OpsMind.Modules.<Name>` in `src/Modules/`.
- A module may reference `OpsMind.BuildingBlocks` and no other module. `BuildingBlocks` references no module.
  Architecture tests enforce both rules.
- Types are `internal` unless they are part of the module's public contract. Reviewers check this rule; no test
  covers it yet.
- A new project under `src/` must be added to `OpsMind.slnx`, contain an `AssemblyMarker` class, and be
  registered in `tests/OpsMind.ArchitectureTests/Support/ArchitectureModel.cs`. The tests fail until it is.
- A decision that changes the architecture needs a record in [`docs/adr/`](docs/adr/README.md).

New packages are discussed in an issue first. Prefer stable releases to previews.

## Synthetic data only

Never include real company, employee or customer data, real IP addresses, or real operational logs. This applies
to code, tests, demo data, issues, screenshots and pull requests. Use invented names, reserved domains such as
`example.com`, and the documentation address ranges `192.0.2.0/24`, `198.51.100.0/24` and `203.0.113.0/24`.

Never commit passwords, API keys, tokens or connection strings. Keep them in .NET User Secrets or environment
variables.

## Reporting problems

Use the issue forms for bugs and feature requests. Report vulnerabilities as described in
[SECURITY.md](SECURITY.md), not in a public issue. Our [Code of Conduct](CODE_OF_CONDUCT.md) applies everywhere
in the project.

Looking for a first task? See [good first issues](docs/open-source/good-first-issues.md).
