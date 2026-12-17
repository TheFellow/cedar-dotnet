# 4bbbf50 — .github/workflows: only run fuzz tests nightly

- **Author:** Evan Vigil-McClanahan <evan.vigilmcclanahan@strongdm.com>
- **Date:** 2026-10-28T08:57:43-07:00 (authored 2026-10-27T16:39:08-07:00)
- **Subject:** .github/workflows: only run fuzz tests nightly

## Rationale

This commit only changes upstream CI and developer tooling. Nothing in it touches
the library's behavior:

- It removes the `Fuzz` step (`mise run test:fuzz`) from `build_and_test.yml`.
- It adds a new `fuzz.yml` workflow. That workflow runs Go fuzz tests for 15 minutes
  on a nightly cron or on manual dispatch, and uploads `**/testdata/fuzz/` inputs
  when a run fails.
- It removes `test:fuzz` from the `ci` task's dependencies in `mise.toml`.
- It adds a note to `DEVELOPMENT.md` about running fuzz tests locally.

None of this affects Go source, public API, evaluation, parsing, or serialization
semantics. The workflows are tied to Go's native fuzzing (`go test -fuzz`) and to
the `mise` task runner, and cedar-dotnet uses neither. Our CI
(`.github/workflows/ci.yml`) has no fuzz job, so there is nothing to move to a
nightly schedule. The C# implementation needs no change.

## Files touched upstream

- `.github/workflows/build_and_test.yml`
- `.github/workflows/fuzz.yml` (new)
- `DEVELOPMENT.md`
- `mise.toml`
