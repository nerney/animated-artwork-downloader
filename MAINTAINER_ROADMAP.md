# Maintainer Review and Roadmap

This document records the repository review and proposed follow-up work so a
future session can continue without repeating the initial comparison.

## Review baseline

- Fork: `nerney/animated-artwork-downloader`
- Upstream: `m8tec/animated-artwork-downloader`
- Fork point: `be9b2626cf8aae1244666f87d860c50a7adf4f6f` (the upstream `main` head
  when reviewed)
- Fork-specific commit reviewed: `1e1a755a749c5243afad1662f1a927126ebc6eb4`
- At review time the fork was one commit ahead of upstream.
- The fork-specific work adds a persistent album queue, per-album progress
  checkpoints and resume support; rechecks cover files before searching; and
  changes the container workflow to publish the fork image.

Recheck the upstream and fork refs before acting on this plan, since they may
have advanced.

## Project shape and conventions

The project is a .NET 10 hosted worker with a small service-based architecture:

1. `LibraryScanner` walks the configured music library and reads album tags.
2. `ArtworkApiClient` queries the Apple Music Animated Artworks API.
3. `CoverSyncOrchestrator` applies the per-album flow and delay.
4. `FfmpegAnimatedCoverConverter` downloads/remuxes HLS content and creates
   animated WebP files.
5. File-backed services store negative search results and the fork's scan
   checkpoint.

The project uses built-in dependency injection and options, structured logging
through `ILogger`/Serilog, Docker Compose configuration, and a multistage Docker
build. The code favors straightforward services and records; avoid introducing
provider abstractions or broad restructuring without a feature that needs them.
There was no test project or explicit app version metadata at review time.

## Current working-tree documentation changes

The review updated these files; they were uncommitted at the time this plan was
written:

- `README.md`: clone from the fork.
- `docker-compose.yml`: run the fork's published downloader image.
- `docker-compose.dev.yml`: use the fork image name for the locally built image.
- `CHANGELOG.md`: start a Keep a Changelog history at the fork point and record
  only post-fork work.

The API repository and public API website references intentionally remain on
upstream because this downloader consumes that service. The fork's public
`latest` GHCR image manifest was verified during review.

Documentation audit found no `CONTRIBUTING.md`, `docs/` tree, wiki reference,
issue/discussion template or URL, badge, screenshot, release link, contributor
list, or applicable NuGet package metadata. The development instructions still
refer to the upstream API repository intentionally.

## Review findings

### Keep

- Resume support is useful and fits the existing worker/service architecture.
- Rechecking output files before API lookup avoids requests for covers that
  appeared after the initial scan.
- The queue uses a schema version, a seven-day age limit, compatibility checks,
  and temporary-file replacement when writing.
- No runtime dependencies were added.

### Risks and technical debt

- `FileScanQueue` serializes and rewrites the entire album list after each
  album. This may create quadratic serialization and disk I/O for large
  libraries.
- API non-success responses are returned as not-found results, which can put
  transient failures into a negative cache with no expiry.
- `LibraryScanner` materializes all recursive directories before scanning and
  can fail on inaccessible parts of the tree.
- ffmpeg output is accumulated in unbounded in-memory lists. Cancellation does
  not explicitly kill and reap the ffmpeg process tree.
- ffmpeg arguments are assembled as a string; consider `ArgumentList` for
  safer argument passing.
- A resumed queue advances past an album after a failed lookup/conversion;
  retry waits for a later full rescan.
- The image runs as root with a writable music mount. Review whether a
  non-root runtime and narrower write access are practical.
- Workflow action tags are mutable. `workflow_dispatch` publishes the fixed
  `latest` tag even when run from a non-main ref.
- The downloader container mounts `${CACHE_DIRECTORY}` at `/data`, while its
  queue and negative cache are stored below the configured library path; the
  `/data` mount appears unused by the downloader.
- There is no test project. Queue compatibility/resume, malformed snapshots,
  API failures, and cancellation are untested.
- The workflow publishes a rolling image but the app has no explicit version
  metadata or release-note automation.

## Prioritized improvements

| Priority | Improvement | Complexity | Reason |
|---|---|---|---|
| 1 | Replace full queue rewrites with a scalable checkpoint strategy | Medium | Avoid repeated serialization and disk writes as libraries grow. |
| 2 | Separate transient API failures from confirmed missing artwork and expire negative cache entries | Medium | Prevent outages from becoming permanent false negatives. |
| 3 | Add focused tests for queue persistence, resume boundaries, and failure handling | Medium | Protect the fork's primary new behavior. |
| 4 | Kill/reap ffmpeg on cancellation, bound captured output, and pass arguments safely | Medium | Improve shutdown reliability, memory use, and process safety. |
| 5 | Make library scanning incremental and resilient to inaccessible directories | Medium–Large | Reduce memory use and improve reliability on large libraries. |

## Roadmap

### Quick wins

- Restrict manual image publication to the intended release ref.
- Remove or explain the unused downloader `/data` mount and
  `CACHE_DIRECTORY` setting.
- Document that a failed album can wait until a later scan for retry.

### Medium term

- Add tests around saved queue compatibility, resume position, malformed queue
  files, and API/conversion failures.
- Correct transient-error versus not-found handling and add a negative-cache
  refresh policy.
- Reduce checkpoint write amplification.
- Make ffmpeg shutdown and output capture robust.

### Long term

- Rework scanning for very large libraries and measure memory/runtime.
- Consider provider modularity only if additional providers are selected.
- Decide whether this fork needs independent versioning and automated tagged
  releases.

## Questions to resolve before expanding scope

1. Should this fork stay focused on the Apple Music API and Navidrome workflow,
   or add providers, playlist support, or richer artwork selection?
2. Which area should lead: large-library performance, retry/cache reliability,
   configuration and Docker UX, or a web UI?
3. Should releases follow upstream tags, or should this fork use independent
   versioning and automated tagged releases?

## Verification status

- Documentation/reference changes were inspected with `git diff --check`.
- The fork repository, its published GHCR manifest, and the public artwork API
  site were verified during the review.
- No build or tests were run.
