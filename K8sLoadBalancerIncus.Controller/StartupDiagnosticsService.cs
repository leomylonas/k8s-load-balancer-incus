using K8sLoadBalancerIncus.Controller.Configuration;
using k8s;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Controller;

/// <summary>
/// Emits startup diagnostics so operators can verify effective configuration.
/// </summary>
internal sealed class StartupDiagnosticsService : IHostedService
{
	private readonly ILogger<StartupDiagnosticsService> _logger;
	private readonly IOptions<ControllerOptions> _options;
	private readonly IKubernetes _kubernetes;

	/// <summary>
	/// Creates a startup diagnostics service.
	/// </summary>
	/// <param name="logger">Logger instance for startup diagnostics output.</param>
	/// <param name="options">Bound controller options.</param>
	/// <param name="kubernetes">Kubernetes API client.</param>
	public StartupDiagnosticsService(ILogger<StartupDiagnosticsService> logger, IOptions<ControllerOptions> options, IKubernetes kubernetes)
	{
		_logger = logger;
		_options = options;
		_kubernetes = kubernetes;
	}

	/// <summary>
	/// Logs non-sensitive startup settings after host startup.
	/// </summary>
	/// <param name="cancellationToken">A token used to cancel startup processing.</param>
	/// <returns>A completed task.</returns>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		var options = _options.Value;

		// Log non-sensitive startup state to make runtime mode obvious.
		_logger.LogInformation(
			"Controller starting with ownership mode {OwnershipMode}, class {Class}, watched namespaces {WatchedNamespaces}, config map {Namespace}/{Name}, incus endpoint {Endpoint}",
			options.ServiceClaimMode,
			options.LoadBalancerClass,
			options.WatchedNamespaces.Count == 0 ? "<all>" : string.Join(",", options.WatchedNamespaces),
			options.DefaultsConfigMapNamespace,
			options.DefaultsConfigMapName,
			options.Incus.ApiEndpoint);
		var kubernetesApiEndpoint = _kubernetes.BaseUri?.ToString() ?? "<unknown>";
		var clusterMode = InferKubernetesClusterMode(kubernetesApiEndpoint);
		_logger.LogInformation(
			"Kubernetes client mode {ClusterMode} connected to API endpoint {KubernetesApiEndpoint}",
			clusterMode,
			kubernetesApiEndpoint);

		return Task.CompletedTask;
	}

	/// <summary>
	/// Stops the startup diagnostics service.
	/// </summary>
	/// <param name="cancellationToken">A token used to cancel shutdown processing.</param>
	/// <returns>A completed task.</returns>
	public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

	/// <summary>
	/// Infers whether the Kubernetes client is operating in in-cluster or remote mode.
	/// </summary>
	/// <param name="kubernetesApiEndpoint">Resolved Kubernetes API endpoint string.</param>
	/// <returns>A best-effort cluster mode label used for startup diagnostics.</returns>
	private static string InferKubernetesClusterMode(string kubernetesApiEndpoint)
	{
		var inClusterHost = Environment.GetEnvironmentVariable("KUBERNETES_SERVICE_HOST");
		if (string.IsNullOrWhiteSpace(inClusterHost))
		{
			return "remote";
		}

		if (!Uri.TryCreate(kubernetesApiEndpoint, UriKind.Absolute, out var endpointUri))
		{
			return "in-cluster";
		}

		// If runtime endpoint matches the in-cluster service host, treat mode as in-cluster.
		return string.Equals(endpointUri.Host, inClusterHost, StringComparison.OrdinalIgnoreCase)
			? "in-cluster"
			: "remote";
	}
}
