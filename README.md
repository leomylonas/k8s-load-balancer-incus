# k8s-load-balancer-incus

`k8s-load-balancer-incus` is a .NET 10 Kubernetes controller that reconciles `Service(type=LoadBalancer)` resources into OVN load balancers in an Incus cluster.

It is designed to provide cloud-style LoadBalancer behavior for self-hosted Kubernetes by managing external VIPs and node backends automatically.

## Architecture

The controller runs as a Kubernetes deployment and continuously reconciles:
- `Service` resources with `spec.type=LoadBalancer`
- `Node` readiness and lifecycle changes
- `EndpointSlice` updates for `externalTrafficPolicy=Local`

Runtime trigger model:
- Startup full-resync to reconcile pre-existing resources.
- Watch-driven reconciliation for `Service`, `Node`, and `EndpointSlice` events.
- Periodic full-resync safety run (`ReconcileIntervalSeconds`) to heal missed watch events and drift.
- Optional namespace scoping via `WatchedNamespaces`; when unset/empty, all namespaces are watched.

Core flow:
1. Determine whether a Service is owned by this controller (`ClassOnly` or `All` mode).
2. Merge controller defaults from ConfigMap with per-Service annotation overrides.
3. Select backend nodes using readiness and traffic-policy rules.
4. Build deterministic desired Incus LB state keyed by Service UID.
5. Upsert/delete Incus OVN LB and update Service status VIP.
6. Enforce cleanup using a Service finalizer and delete policy.

## Supported Features (v1)

- .NET 10 runtime.
- KubeOps-based operator host with leader election support.
- Ownership modes:
  - `ClassOnly`: reconcile only matching `spec.loadBalancerClass`
  - `All`: reconcile all `type=LoadBalancer` Services
- Protocols: TCP and UDP.
- Backend model: NodeIP + NodePort.
- `externalTrafficPolicy` support:
  - `Cluster`: all eligible nodes
  - `Local`: nodes with local ready endpoints only
- Defaults from one fixed ConfigMap (watched each reconcile cycle).
- Per-Service annotation overrides for operational settings.
- Incus TLS client certificate authentication.
- Finalizer-based deletion handling with configurable retain/delete behavior.

## Non-goals (v1)

- No CRD/API extension.
- No PodIP direct backend mode.
- No SCTP.
- No credential overrides from Service annotations.

## Service Annotation Reference

- `incus.ovn/project`: overrides target Incus project.
- `incus.ovn/network`: overrides target OVN network.
- `incus.ovn/delete-policy`: `delete` or `retain`.

## ConfigMap Defaults Reference

Default ConfigMap keys:
- `project`
- `network`
- `deletePolicy`

These are baseline defaults and can be overridden by Service annotations.

## Environment Variables (Controller Options)

All options are bound under `Controller__*`.

### Environment Variable Reference

| Variable | Required | Default | Description |
|---|---|---|---|
| `Controller__ServiceClaimMode` | Optional | `ClassOnly` | Service ownership mode enum. `ClassOnly` reconciles only `type=LoadBalancer` Services whose `spec.loadBalancerClass` matches `Controller__LoadBalancerClass`; `All` reconciles every `type=LoadBalancer` Service regardless of class. |
| `Controller__LoadBalancerClass` | Optional | `incus.ovn/load-balancer` | `spec.loadBalancerClass` value used when claim mode is `ClassOnly`. |
| `Controller__Finalizer` | Optional | `incus.ovn/load-balancer-finalizer` | Finalizer key applied to managed Services. |
| `Controller__DefaultsConfigMapNamespace` | Optional | `kube-system` | Namespace of defaults ConfigMap consumed by controller. |
| `Controller__DefaultsConfigMapName` | Optional | `incus-lb-controller-defaults` | Name of defaults ConfigMap consumed by controller. |
| `Controller__ReconcileIntervalSeconds` | Optional | `60` | Interval in seconds between periodic full-resync safety runs (watches are primary trigger source). |
| `Controller__WatchedNamespaces__0` (and indexed entries) | Optional | _unset_ | Optional list of namespaces to watch/reconcile. When unset or empty, all namespaces are watched. |
| `Controller__Incus__ApiEndpoint` | Yes | `https://incus.example:8443` | Incus API endpoint URL. |
| `Controller__Incus__DefaultProject` | Yes | `default` | Default Incus project for managed load balancers. |
| `Controller__Incus__DefaultNetwork` | Yes | `ovn` | Default Incus OVN network for managed load balancers. |
| `Controller__Incus__CaCertificatePath` | Optional | `/var/run/secrets/incus/ca.crt` | PEM CA certificate path used for Incus server chain validation fallback when certificate pinning and error-ignore mode are not used. |
| `Controller__Incus__ServerCertificatePath` | Optional | `/var/run/secrets/incus/server.crt` | Optional pinned server certificate path used for certificate thumbprint pinning. |
| `Controller__Incus__ClientCertificatePath` | Yes | `/var/run/secrets/incus/tls.crt` | Client certificate path used for mTLS authentication to Incus. |
| `Controller__Incus__ClientKeyPath` | Yes | `/var/run/secrets/incus/tls.key` | Client private key path used for mTLS authentication to Incus. |
| `Controller__Incus__IgnoreServerCertificateErrors` | Optional | `false` | If `true`, bypasses all Incus server TLS certificate validation errors (insecure). |

### Environment Variable Reference (Serilog)

| Variable | Required | Default | Description |
|---|---|---|---|
| `Serilog__MinimumLevel__Default` | Optional | `Information` | Global Serilog minimum level (`Verbose`, `Debug`, `Information`, `Warning`, `Error`, `Fatal`). 

## Incus TLS Configuration and Behavior

Incus is the authoritative allocator for load balancer listen addresses. The controller does not request a specific VIP from Incus and instead reads the allocated `listen_address` back, then publishes it into `Service.status.loadBalancer.ingress`.

For TLS verification, precedence is:
1. If `Controller__Incus__IgnoreServerCertificateErrors=true`, all server certificate errors are ignored.
2. Else if `Controller__Incus__ServerCertificatePath` exists, server certificate thumbprint is pinned to that cert.
3. Else the server certificate chain is validated using `Controller__Incus__CaCertificatePath`.

## Secret Requirements

Incus TLS Secret must provide:
- `tls.crt`
- `tls.key`

Optional:
- `ca.crt` (used for CA-chain validation fallback)
- `server.crt` (used for pinned server-certificate validation)

At least one server-verification strategy must be valid at runtime:
1. `ignoreServerCertificateErrors=true` (insecure; bypasses validation), or
2. valid `server.crt` pinning, or
3. valid `ca.crt` chain validation.

## In-cluster and Remote Cluster Modes

The controller uses Kubernetes client auto-detection:
- In-cluster credentials are used when running inside Kubernetes.
- If in-cluster configuration is unavailable, kubeconfig fallback is used (for remote/dev execution).

For remote mode, provide a valid kubeconfig in the runtime environment expected by KubernetesClient.

## Helm Deployment

Helm chart deployment instructions and the full values reference are documented in:

- [`helm/k8s-load-balancer-incus/README.md`](/home/leo/repos/personal/k8s-load-balancer-incus/helm/k8s-load-balancer-incus/README.md)

## Development

Build:

```bash
dotnet build K8sLoadBalancerIncus.sln
```

Run tests:

```bash
dotnet test K8sLoadBalancerIncus.Tests/K8sLoadBalancerIncus.Tests.csproj
```

CI is configured in [`.github/workflows/ci.yml`](/home/leo/repos/personal/k8s-load-balancer-incus/.github/workflows/ci.yml) to run restore, build, and tests on push/PR.

## Docker

Build the controller container image from the repository root:

```bash
docker build -t k8s-load-balancer-incus-controller:local .
```

Run locally (example):

```bash
docker run --rm \
  -e Controller__Incus__ApiEndpoint=https://incus.example:8443 \
  -e Controller__Incus__DefaultProject=default \
  -e Controller__Incus__DefaultNetwork=ovn \
  -e Controller__Incus__ClientCertificatePath=/var/run/secrets/incus/tls.crt \
  -e Controller__Incus__ClientKeyPath=/var/run/secrets/incus/tls.key \
  -v /path/to/incus-tls:/var/run/secrets/incus:ro \
  k8s-load-balancer-incus-controller:local
```

## Test Strategy

- Unit tests for:
	- configuration/constants/models contracts
	- ownership policy and annotation/default precedence
	- backend node selection behavior
	- worker/reconciler construction and key guard paths
- Integration-style tests for:
	- `IncusLoadBalancerClient` HTTP behavior via in-memory/fake `HttpMessageHandler` (no live Incus dependency)
	- targeted orchestration interactions with mocked interfaces/dependencies (`Moq`)
- E2E smoke (cluster-level) should validate Helm install, leader election, and runtime reconciliation behavior.

### Testing Framework

- Test runner: `xUnit`
- Mocking library: `Moq`
- Scope:
	- Per-type test files (one test file per controller class/interface)
	- Contract tests for interfaces and constants
	- Behavior tests for implementation classes

### Running Test Suites

Run all tests:

```bash
dotnet test K8sLoadBalancerIncus.sln
```

Run only controller tests project:

```bash
dotnet test K8sLoadBalancerIncus.Tests/K8sLoadBalancerIncus.Tests.csproj
```

Run a specific test class:

```bash
dotnet test K8sLoadBalancerIncus.Tests/K8sLoadBalancerIncus.Tests.csproj --filter \"FullyQualifiedName~IncusLoadBalancerClientTests\"
```

Run by category pattern (example: interface contract tests by filename/class naming):

```bash
dotnet test K8sLoadBalancerIncus.Tests/K8sLoadBalancerIncus.Tests.csproj --filter \"FullyQualifiedName~IIncusLoadBalancerClientTests\"
```

Verbose output:

```bash
dotnet test K8sLoadBalancerIncus.sln -v detailed
```

## Observability and Troubleshooting

- Controller logs are structured and use level-appropriate severity across startup, watch processing, config resolution, reconciliation decisions, and Incus API operations.
- Logging is implemented with Serilog and writes to the console through the async sink (`WriteTo.Async(...Console(...))`) to reduce sync I/O overhead on reconcile paths.
- Startup includes an Incus API connectivity probe; if the probe fails, the controller startup fails fast instead of running in a degraded state.
- Startup diagnostics include the inferred Kubernetes client mode (`in-cluster` or `remote`) and resolved Kubernetes API endpoint.
- Configure verbosity through Serilog settings (for example `Serilog__MinimumLevel__Default=Debug`).
- Events should be emitted for operational transitions (extend in integration phase if required).
- Common failure domains:
  - Invalid/missing Incus TLS secret.
  - ConfigMap missing or malformed values.
  - Insufficient RBAC for Services/Nodes/EndpointSlices/Leases.
  - Network connectivity failure to Incus API endpoint.

## Upgrade Notes

- Keep annotation keys backward compatible.
- Keep deterministic LB naming (`k8s-svc-{serviceUID}`) stable across releases.
- Validate Helm value changes in staging before production rollout.

## Contribution Guidance

- Follow `AGENTS.md` coding and comment standards.
- Add/update unit tests for all behavior changes.
- Update README and Helm values whenever configuration or annotations change.
