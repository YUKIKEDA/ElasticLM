# Changelog

All notable changes to ElasticLM are listed here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). A 0.x minor
version may break the public API, the license token format, or the wire
protocol; an entry says so when it does.

## [Unreleased]

## [1.0.0-rc.2] - 2026-11-29

The second preview, published only as a GitHub prerelease: nothing goes to nuget.org or GHCR.

### Fixed

- The release files hold the documentation site: `elasticlm-docs-<version>.zip` opens from disk (`index.html` for
  English, `ja/index.html` for Japanese), without a web server. It has no search. `1.0.0-rc.1` had no copy of the
  site.

## [1.0.0-rc.1] - 2026-11-29

The first preview, published only as a GitHub prerelease: nothing goes to nuget.org or GHCR.

### Added

- The release workflow: the three executables and `libelasticlm` for seven runtime identifiers, the two NuGet packages,
  `SHA256SUMS`, build provenance attestations, and an SBOM.
