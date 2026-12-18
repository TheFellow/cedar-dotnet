# d8ff0a1 — .github/workflows: cache the fuzz corpus between nightly runs

- **Author:** Evan Vigil-McClanahan <evan.vigilmcclanahan@strongdm.com>
- **Date:** 2026-10-28T15:49:17-07:00 (committed 2026-10-29T14:13:44-07:00)
- **Subject:** .github/workflows: cache the fuzz corpus between nightly runs

## Rationale

This commit changes only upstream CI configuration. It adds steps to the
nightly Go fuzzing workflow that find the Go fuzz cache directory
(`$(go env GOCACHE)/fuzz`), restore it with `actions/cache/restore@v4` before
`mise run test:fuzz 15m`, and save it with `actions/cache/save@v4` afterwards
(`if: always()`). That way the fuzz corpus carries over between runs.

It makes no change to library semantics, public API, or tests. The change is
tied to Go's native fuzzing tooling and to upstream's `mise` task runner.
cedar-dotnet has no equivalent nightly fuzz workflow: `.github/workflows/`
contains only `ci.yml`, and there is no Go-style fuzz corpus to cache. Nothing
needs to be ported.

## Files touched

- `.github/workflows/fuzz.yml` (+18 lines)
