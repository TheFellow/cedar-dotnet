# f0c1eb1 — cedar-go: move `make test` to mise

- **Upstream commit:** f0c1eb179bd61962b6402fa2cde77a0c97273ea4
- **Author:** Patrick Jakubowski <patrick.jakubowski@delinea.com>
- **Date:** 2026-10-13 16:13:33 -0700 (committed 2026-10-14T15:03:43-07:00)

## Rationale

This commit only changes upstream build and developer tooling. It removes the `test` target from the
Makefile and adds a `[tasks.test]` entry in `mise.toml` that runs `go test -shuffle=on ${usage_package}`.
It also points the CI workflow and DEVELOPMENT.md at `mise run test`. Library code, tests and
Cedar semantics are unchanged. cedar-dotnet uses its own .NET build and test setup (`dotnet test` /
xUnit), so there is nothing to port.

## Touched upstream files

- `.github/workflows/build_and_test.yml` — CI test step now runs `mise run test`
- `DEVELOPMENT.md` — docs now say `mise run test` instead of `make test`
- `Makefile` — removed the `test` target and its `.PHONY` entry
- `mise.toml` — added a `test` task with an optional package argument and shuffled test order
