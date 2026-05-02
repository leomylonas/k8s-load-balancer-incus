namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Reads default behavior values from the configured Kubernetes ConfigMap.
/// </summary>
public interface IConfigMapDefaultsProvider
{
	/// <summary>
	/// Gets default key-value pairs for service configuration.
	/// </summary>
	/// <param name="cancellationToken">A token used to cancel the request.</param>
	/// <returns>A key-value map containing resolved default values.</returns>
	Task<IReadOnlyDictionary<string, string>> GetDefaultsAsync(CancellationToken cancellationToken);
}
