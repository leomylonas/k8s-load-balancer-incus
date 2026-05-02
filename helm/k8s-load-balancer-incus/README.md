# Helm Chart: k8s-load-balancer-incus

## Helm Deployment

Chart path: `helm/k8s-load-balancer-incus`

Install:

```bash
helm upgrade --install incus-lb-controller ./helm/k8s-load-balancer-incus \
  --namespace incus-lb-system \
  --create-namespace
```

By default, the chart expects an existing TLS secret. Set `incus.tlsSecret.create=true` to have Helm create the secret from values.

## Helm Values Reference

| Property | Required | Default | Description |
|---|---|---|---|
| `replicaCount` | Optional | `2` | Number of controller pod replicas. Use `>=2` for failover with leader election. |
| `image.repository` | Yes | `ghcr.io/example/k8s-load-balancer-incus-controller` | Controller container image repository. |
| `image.tag` | Yes | `latest` | Controller container image tag. |
| `image.pullPolicy` | Optional | `IfNotPresent` | Kubernetes image pull policy for controller container. |
| `serviceAccount.create` | Optional | `true` | Whether Helm should create a dedicated ServiceAccount. |
| `serviceAccount.name` | Optional | `""` | Explicit ServiceAccount name; auto-generated when empty and create=true. |
| `controller.serviceClaimMode` | Optional | `ClassOnly` | Ownership mode enum: `ClassOnly` or `All`. |
| `controller.loadBalancerClass` | Optional | `incus.ovn/load-balancer` | `spec.loadBalancerClass` value used when claim mode is `ClassOnly`. |
| `controller.finalizer` | Optional | `incus.ovn/load-balancer-finalizer` | Finalizer added to managed Services. |
| `controller.defaultsConfigMapNamespace` | Optional | `kube-system` | Namespace where controller reads defaults ConfigMap. |
| `controller.defaultsConfigMapName` | Optional | `incus-lb-controller-defaults` | Name of defaults ConfigMap used by controller. |
| `controller.reconcileIntervalSeconds` | Optional | `60` | Interval in seconds between periodic full-resync safety runs (watches are primary trigger source). |
| `controller.watchedNamespaces` | Optional | `[]` | Optional namespace allowlist. When empty, controller watches and reconciles all namespaces. |
| `serilog.minimumLevel.default` | Optional | `Information` | Serilog global minimum level (`Verbose`, `Debug`, `Information`, `Warning`, `Error`, `Fatal`). |
| `incus.apiEndpoint` | Yes | `https://incus.example:8443` | Incus API endpoint URL. |
| `incus.defaultProject` | Yes | `default` | Default Incus project used for managed load balancers. |
| `incus.defaultNetwork` | Yes | `ovn` | Default Incus OVN network used for managed load balancers. |
| `incus.serverCertificatePath` | Optional | `/var/run/secrets/incus/server.crt` | Optional pinned server certificate path for thumbprint validation. |
| `incus.ignoreServerCertificateErrors` | Optional | `false` | If `true`, bypasses all Incus server TLS certificate validation checks. |
| `incus.tlsSecret.create` | Optional | `false` | If `true`, Helm creates the Incus TLS Secret from values in `incus.tlsSecret.data.*`. |
| `incus.tlsSecret.name` | Yes | `incus-lb-controller-tls` | Secret name mounted by the controller for Incus TLS materials. |
| `incus.tlsSecret.data.tlsCrt` | Conditionally required | `""` | PEM client certificate content for `tls.crt` when `incus.tlsSecret.create=true`. |
| `incus.tlsSecret.data.tlsKey` | Conditionally required | `""` | PEM client private key content for `tls.key` when `incus.tlsSecret.create=true`. |
| `incus.tlsSecret.data.caCrt` | Optional | `""` | Optional PEM CA certificate content for `ca.crt` in created secret. |
| `incus.tlsSecret.data.serverCrt` | Optional | `""` | Optional PEM pinned server certificate content for `server.crt` in created secret. |
| `defaultsConfigMap.create` | Optional | `true` | Whether Helm should create the defaults ConfigMap resource. |
| `defaultsConfigMap.name` | Yes | `incus-lb-controller-defaults` | Name of ConfigMap to create/use for defaults. |
| `defaultsConfigMap.namespace` | Yes | `kube-system` | Namespace for ConfigMap to create/use. |
| `defaultsConfigMap.data.project` | Optional | `default` | Default Incus project fallback used when Service has no project override annotation. |
| `defaultsConfigMap.data.network` | Optional | `ovn` | Default Incus network fallback used when Service has no network override annotation. |
| `defaultsConfigMap.data.deletePolicy` | Optional | `delete` | Default cleanup policy (`delete` or `retain`) for managed Incus load balancers. |
