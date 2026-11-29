# Changelog

All notable changes to ElasticLM are listed here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). A 0.x minor
version may break the public API, the license token format, or the wire
protocol; an entry says so when it does.

## [Unreleased]

## [1.0.0-rc.2] - 2026-11-29

The second preview, published only as a GitHub prerelease: nothing goes to nuget.org or GHCR.

### Added

- Figures of the parts and the flows in the documentation: on the explanation and reference pages, in the tutorials,
  and in the how-to guides, in English and Japanese.
- The entry page of the documentation lists every page, the reference and explanation pages included.

### Changed

- The long paragraphs, list items, and table cells of the documentation are split so that each holds one point. Steps
  are numbered lists, and error and output lines are blocks of their own.
- Outside table cells, three or more links are a bulleted list, not a sentence.
- The entry page says that ElasticLM is distributed as GitHub prereleases during the trial, and that each prerelease
  holds its documentation as `elasticlm-docs-<version>.zip`.
- The documentation and the repository's README no longer link to the project's design and roadmap.
- The Japanese pages write リース for a lease where they wrote 貸し出す.

### Fixed

- The release files hold the documentation site: `elasticlm-docs-<version>.zip` opens from disk (`index.html` for
  English, `ja/index.html` for Japanese), without a web server. It has no search. `1.0.0-rc.1` had no copy of the
  site.
- Every page of the documentation, in English and Japanese, was read against the code, and the statements found to
  differ from it were corrected.
- The XML docs of `LicenseClient` and the comment of `elm_client_destroy` in `elasticlm.h` say that they also send the
  releases owed for borrows whose answer did not come or was not taken.
- The XML docs of `IClockGuard.AcceptServerTime` say that it runs after the license file of an online activation, a
  trial, or a refresh is kept, not only after a refresh.

## [1.0.0-rc.1] - 2026-11-29

The first preview, published only as a GitHub prerelease: nothing goes to nuget.org or GHCR.

### Added

- The release workflow: the three executables and `libelasticlm` for seven runtime identifiers, the two NuGet packages,
  `SHA256SUMS`, build provenance attestations, and an SBOM.
