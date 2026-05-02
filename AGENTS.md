# AGENTS.md

This document defines implementation and maintenance standards for `k8s-load-balancer-incus`.

## Mission

Build and maintain a production-grade .NET 10 controller that reconciles Kubernetes LoadBalancer Services into Incus OVN load balancers with deterministic, idempotent behavior.

## Architecture Boundaries

- Controller ownership and reconcile flow live in controller runtime code.
- Reconcile triggering is watch-driven (`Service`, `Node`, `EndpointSlice`) with a periodic full-resync safety backstop.
- Incus transport/integration logic lives behind `IIncusLoadBalancerClient`.
- Configuration merge logic (ConfigMap + annotation override) must stay isolated and unit-testable.
- Backend node selection logic must remain pure and unit-testable.
- Helm chart must remain the primary deployment contract.

## Ownership Rules

- Never reconcile non-`LoadBalancer` Services.
- Respect configured claim mode:
  - `ClassOnly`: class must match exactly.
  - `All`: all LB Services are in scope.
- Finalizer is required before provisioning external state.

## Reconcile and Idempotency Rules

- Reconcile must be safe to run repeatedly with no behavioral drift.
- Startup must reconcile pre-existing resources (not only future watch events).
- Incus resource naming must remain deterministic by Service UID.
- Incus is the source of truth for LB listen addresses; the controller must read back and publish the Incus-assigned VIP.
- Delete path must be idempotent (missing external resource is success).
- External failures must not crash process; they must be logged and retried on subsequent reconcile loops.

## Configuration Rules

- One fixed defaults ConfigMap location (`namespace/name`) provides baseline values.
- `WatchedNamespaces` controls namespace scope; empty means all namespaces.
- Service annotations may override only operational keys.
- VIP override annotations are not supported; listen address allocation is owned by Incus.
- Credentials and global safety settings must never be overridden by Service annotations.
- Controller options must be strongly typed and validated on startup.

## Coding Standards

- Target framework: `net10.0`.
- Use KubeOps-compatible host wiring.
- Prefer dependency injection for all external dependencies.
- Keep reconciliation logic composable with explicit interfaces.
- Avoid hidden state; keep behavior explicit and testable.

## Commenting Standards (Strict Everywhere)

- XML documentation comments are required for:
  - all classes
  - all methods
  - all public/internal properties
  - all interfaces
- Inline comments are required in all non-trivial code paths to explain:
  - intent
  - safety constraints
  - edge-case handling
  - invariants
- Comments must explain *why*, not merely restate *what*.

## Testing Expectations

Minimum required test coverage areas for behavior changes:
- service ownership filtering
- defaults + annotation precedence
- protocol/listener translation
- backend node eligibility (`Cluster` and `Local`)
- finalizer + delete policy behavior
- idempotent no-op reconciliation behavior

Integration/E2E changes must include updated or new validation scenarios.

## Error Handling Conventions

- Log actionable context: namespace/name, operation, and external target.
- Preserve reconciliation loop liveness on all recoverable failures.
- Treat transient external API failures as retryable.
- Do not swallow exceptions silently.

## Release and Versioning

- Bump chart and app versions together for release tags.
- Keep annotation and config contracts backward compatible when possible.
- Document breaking changes in README upgrade notes.

## Documentation Maintenance

Any change to behavior, configuration, annotations, or deployment must update:
- `README.md`
- Helm chart values/templates (if deployment-facing)
- this `AGENTS.md` (if standards or lifecycle expectations changed)
