# ba7db43 — x/exp/schema/validate: build request environments once per Validator

- **Upstream commit:** ba7db4388a650de7c52c8816614ff51a8cc9324f
- **Author:** Neenad Ingole <neenad@manifold.security>
- **Date:** 2026-10-17T15:59:34+02:00 (committed 2026-11-10T09:05:34-08:00)

## Summary

This is a performance fix (upstream issue #177). Before it, `Validator.Policy` called `generateRequestEnvs()` on every call. Each call converted the context record of every schema action again, so validating n policies cost quadratic time when contexts grew with the policy set. The commit adds the fields `envsOnce sync.Once` and `envs []requestEnv` to `Validator`. It also adds a `requestEnvs()` helper that builds the environments lazily on the first `Policy` call and then reuses them. `Policy` now calls `v.requestEnvs()` instead of `v.generateRequestEnvs()`. The commit also adds a benchmark (`bench_test.go`) and a concurrent-use race test (`concurrent_test.go`). Validation behaviour does not change.

## Rationale for skipping

The C# port already builds the request environments only once per validator. It does so eagerly, which is stricter than this commit's lazy approach:

- `src/Cedar.Schema/SchemaValidator.cs`: the constructor runs `_requestEnvironments = [.. RequestEnvironment.Generate(schema)];` and stores the result in a `readonly ImmutableArray<RequestEnvironment>`.
- `src/Cedar.Schema/Internal/Validate/PolicyValidator.cs`: reads `validator.RequestEnvironments` directly. `RequestEnvironment.FilterForPolicy` always returns a new `List<>`, so nothing changes the shared array.

C# never had the quadratic cost, so there is nothing to fix. An immutable array built in the constructor is safe to share across threads without `sync.Once`, `Lazy<T>` or locks. The new Go tests only exercise the lazy-init and race behaviour, which has no C# equivalent. The benchmark is Go-specific, and the follow-up commit d2c6035 (already acknowledged, see `semport/skipped/d2c6035.md`) deletes both new test files again. That follow-up also moves upstream to building the environments eagerly in `New`, which matches the current C# design.

## Touched upstream files

- `x/exp/schema/validate/bench_test.go` (added)
- `x/exp/schema/validate/concurrent_test.go` (added)
- `x/exp/schema/validate/policy.go`
- `x/exp/schema/validate/request_env.go`
- `x/exp/schema/validate/validator.go`
