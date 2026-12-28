# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project will follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html) from its first release, v0.1.0.

## [Unreleased]

### Added

- .NET 10 solution with the `BuildingBlocks`, `Identity` and `Tenancy` projects. They contain no features yet.
- Architecture tests that enforce module boundaries in Debug and Release builds.
- Build policy: pinned SDK, central package versions, warnings as errors and NuGet vulnerability audit.
- Architecture decision records 0001 to 0005 and the project roadmap.
- API host with health endpoints, structured logging, an OpenAPI document, rate limiting, request size limit, security headers and problem details.
- Incident Replay API on synthetic data: timeline, rule-based analysis as of any moment, turning points and
  similar past incidents.
- Incident Replay screen: interactive timeline, evidence, hypotheses, suggested steps and similar incidents.
- Turkish (default) and English for the interface, the API and the analysis texts, chosen in the interface.
- Bilingual website with a live replay, and a demo that runs without a server from exported API answers.
- Container image that runs as a non-root user, with a vulnerability scan in CI.
- Release and GitHub Pages workflows. They publish nothing while the repository is private.
- Continuous integration with Debug and Release tests, end-to-end tests, dependency audits and a secret scan.
- Contributor documentation, issue forms and a pull request template.
