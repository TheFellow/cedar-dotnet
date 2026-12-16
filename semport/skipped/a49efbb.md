# a49efbb — test: remove accidentally committed build output

- Author: Patrick Jakubowski <patrick.jakubowski@delinea.com>
- Date: 2026-10-14 (author date 2026-10-14T15:36:32-07:00; committed 2026-10-14T15:38:38-07:00)
- Subject: test: remove accidentally committed build output

## Rationale

This is repository cleanup only. The commit deletes
`test/cedar-json-parity-tool/target/`, the Cargo build output from a local Rust
experiment that was accidentally included in 2624a85 ("cedar-go: add a ci task
and run CI entirely through mise"). It removes 2410 files (35,429 deletions):
`.rustc_info.json`, `CACHEDIR.TAG`, `debug/.cargo-lock`, `.fingerprint/*`
entries, incremental-compilation artifacts, and similar files. The upstream
history says nothing in the repository uses them.

No file outside `target/` changes. Library code, behavior, public API, and test
corpora all stay the same. cedar-dotnet never imported this directory. The only
local mentions of `cedar-json-parity-tool` are the earlier skip breadcrumbs
`semport/skipped/2624a85.md` and `semport/skipped/a479664.md`. That leaves
nothing to port.

## Files touched

All 2410 deleted paths are under one directory:

- `test/cedar-json-parity-tool/target/**` (Cargo build output: `.rustc_info.json`,
  `CACHEDIR.TAG`, `debug/.cargo-lock`, `debug/.fingerprint/*`,
  `debug/incremental/*`, and so on)
