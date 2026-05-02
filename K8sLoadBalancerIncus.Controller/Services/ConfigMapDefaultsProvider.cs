using K8sLoadBalancerIncus.Controller.Configuration;
using k8s;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Fetches and caches defaults from a fixed ConfigMap location.
/// </summary>
public sealed class ConfigMapDefaultsProvider : IConfigMapDefaultsProvider
{
	private readonly IKubernetes _kubernetes;
	private readonly ControllerOptions _options;
	private readonly ILogger<ConfigMapDefaultsProvider> _logger;

	/// <summary>
	/// Creates a defaults provider.
	/// </summary>
	/// <param name="kubernetes">Kubernetes API client.</param>
	/// <param name="options">Bound controller options.</param>
	/// <param name="logger">Logger instance.</param>
	public ConfigMapDefaultsProvider(
		IKubernetes kubernetes,
		IOptions<ControllerOptions> options,
		ILogger<ConfigMapDefaultsProvider> logger)
	{
		_kubernetes = kubernetes;
		_options = options.Value;
		_logger = logger;
	}

	/// <summary>
	/// Loads default settings from the configured ConfigMap.
	/// </summary>
	/// <param name="cancellationToken">A token used to cancel the request.</param>
	/// <returns>A key-value map containing effective defaults for this reconciliation cycle.</returns>
	public async Task<IReadOnlyDictionary<string, string>> GetDefaultsAsync(CancellationToken cancellationToken)
	{
		try
		{
			_logger.LogTrace(
				"Reading defaults ConfigMap {Namespace}/{Name}",
				_options.DefaultsConfigMapNamespace,
				_options.DefaultsConfigMapName);
			// Read configured ConfigMap each reconcile loop so live config updates are reflected.
			var configMap = await _kubernetes.CoreV1.ReadNamespacedConfigMapAsync(
				_options.DefaultsConfigMapName,
				_options.DefaultsConfigMapNamespace,
				cancellationToken: cancellationToken);

			var resolvedDefaults = configMap.Data?.ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.OrdinalIgnoreCase)
				?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			_logger.LogDebug(
				"Loaded {Count} defaults from ConfigMap {Namespace}/{Name}",
				resolvedDefaults.Count,
				_options.DefaultsConfigMapNamespace,
				_options.DefaultsConfigMapName);
			return resolvedDefaults;
		}
		catch (Exception ex)
		{
			// Fall back to empty defaults so reconciliation remains available even if ConfigMap read fails.
			_logger.LogWarning(
				ex,
				"Failed to read defaults ConfigMap {Namespace}/{Name}; using empty defaults for this cycle",
				_options.DefaultsConfigMapNamespace,
				_options.DefaultsConfigMapName);

			return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		}
	}
}
