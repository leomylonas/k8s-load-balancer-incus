using K8sLoadBalancerIncus.Controller.Models;
using k8s.Models;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Resolves effective service configuration by layering defaults and annotations.
/// </summary>
public interface IServiceAnnotationParser
{
	/// <summary>
	/// Builds effective configuration for a specific service.
	/// </summary>
	/// <param name="service">The Kubernetes Service being resolved.</param>
	/// <param name="defaults">Default values loaded from the configured ConfigMap.</param>
	/// <returns>The effective resolved service configuration.</returns>
	ResolvedServiceConfiguration Resolve(V1Service service, IReadOnlyDictionary<string, string> defaults);
}
