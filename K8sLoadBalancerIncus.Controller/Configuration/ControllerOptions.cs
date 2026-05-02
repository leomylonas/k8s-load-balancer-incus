using System.ComponentModel.DataAnnotations;

namespace K8sLoadBalancerIncus.Controller.Configuration;

/// <summary>
/// Root configuration for the controller runtime.
/// </summary>
public sealed class ControllerOptions
{
	/// <summary>
	/// Configuration section key.
	/// </summary>
	public const string SectionName = "Controller";

	/// <summary>
	/// Gets or sets the service claim mode.
	/// </summary>
	[Required]
	public ServiceClaimMode ServiceClaimMode { get; set; } = ServiceClaimMode.ClassOnly;

	/// <summary>
	/// Gets or sets the class name used when claim mode is `class-only`.
	/// </summary>
	[Required]
	public string LoadBalancerClass { get; set; } = "incus.ovn/load-balancer";

	/// <summary>
	/// Gets or sets the finalizer name applied to managed services.
	/// </summary>
	[Required]
	public string Finalizer { get; set; } = "incus.ovn/load-balancer-finalizer";

	/// <summary>
	/// Gets or sets the namespace that contains default behavior ConfigMap.
	/// </summary>
	[Required]
	public string DefaultsConfigMapNamespace { get; set; } = "kube-system";

	/// <summary>
	/// Gets or sets the name of the default behavior ConfigMap.
	/// </summary>
	[Required]
	public string DefaultsConfigMapName { get; set; } = "incus-lb-controller-defaults";

	/// <summary>
	/// Gets or sets a delay between full reconciliation loops.
	/// </summary>
	[Range(5, 3600)]
	public int ReconcileIntervalSeconds { get; set; } = 60;

	/// <summary>
	/// Gets or sets the namespaces that should be watched and reconciled.
	/// When empty, all namespaces are watched.
	/// </summary>
	public List<string> WatchedNamespaces { get; set; } = new();

	/// <summary>
	/// Gets or sets the nested Incus API options.
	/// </summary>
	[Required]
	public IncusOptions Incus { get; set; } = new();
}

/// <summary>
/// Settings used for Incus API connectivity and authentication.
/// </summary>
public sealed class IncusOptions
{
	/// <summary>
	/// Gets or sets the Incus API endpoint URL.
	/// </summary>
	[Required]
	public string ApiEndpoint { get; set; } = "https://incus.example:8443";

	/// <summary>
	/// Gets or sets the default Incus project.
	/// </summary>
	[Required]
	public string DefaultProject { get; set; } = "default";

	/// <summary>
	/// Gets or sets the default OVN network.
	/// </summary>
	[Required]
	public string DefaultNetwork { get; set; } = "ovn";

	/// <summary>
	/// Gets or sets PEM CA certificate path.
	/// </summary>
	public string? CaCertificatePath { get; set; } = "/var/run/secrets/incus/ca.crt";

	/// <summary>
	/// Gets or sets optional pinned Incus server certificate path.
	/// </summary>
	public string? ServerCertificatePath { get; set; } = "/var/run/secrets/incus/server.crt";

	/// <summary>
	/// Gets or sets client TLS certificate path.
	/// </summary>
	[Required]
	public string ClientCertificatePath { get; set; } = "/var/run/secrets/incus/tls.crt";

	/// <summary>
	/// Gets or sets client TLS key path.
	/// </summary>
	[Required]
	public string ClientKeyPath { get; set; } = "/var/run/secrets/incus/tls.key";

	/// <summary>
	/// Gets or sets a value indicating whether server TLS certificate errors should be ignored.
	/// </summary>
	public bool IgnoreServerCertificateErrors { get; set; }
}
