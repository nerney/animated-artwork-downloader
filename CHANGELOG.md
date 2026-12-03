# Changelog

All notable changes to this fork are documented here. This changelog starts at
the fork point and does not repeat changes already present in upstream.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added

- Save the pending album scan queue and checkpoint progress so an interrupted
  sync can resume for up to seven days.

### Changed

- Publish and use the fork's `ghcr.io/nerney/animated-artwork-downloader:latest`
  container image.
- Use the fork's GitHub repository URL in the clone instructions.

### Fixed

- Recheck configured artwork files before making an API request so covers
  created after the library scan are not searched for again.
