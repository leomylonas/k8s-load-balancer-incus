using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Constants;
using K8sLoadBalancerIncus.Controller.Models;
using k8s.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Applies annotation overrides over global defaults while preserving safety boundaries.
/// </summary>
public sealed class ServiceAnnotationParser : IServiceAnnotationParser
{
	private readonly ControllerOptions _options;
	private readonly ILogger<ServiceAnnotationParser> _logger;

	/// <summary>
	/// Creates the parser with access to root options.
	/// </summary>
	/// <param name="options">Bound controller options.</param>
	/// <param name="logger">Logger instance.</param>
	public ServiceAnnotationParser(IOptions<ControllerOptions> options, ILogger<ServiceAnnotationParser>? logger = null)
	{
		_options = options.Value;
		_logger = logger ?? NullLogger<ServiceAnnotationParser>.Instance;
	}

	/// <summary>
	/// Resolves effective service settings by layering ConfigMap defaults and Service annotations.
	/// </summary>
	/// <param name="service">The Kubernetes Service being resolved.</param>
	/// <param name="defaults">Default values loaded from the configured ConfigMap.</param>
	/// <returns>The effective resolved service configuration.</returns>
	public ResolvedServiceConfiguration Resolve(V1Service service, IReadOnlyDictionary<string, string> defaults)
	{
		var annotations = service.Metadata?.Annotations ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		_logger.LogTrace(
			"Resolving service config for {Namespace}/{Name} with {DefaultCount} defaults and {AnnotationCount} annotations",
			service.Metadata?.NamespaceProperty,
			service.Metadata?.Name,
			defaults.Count,
			annotations.Count);

		// Start with safest stable defaults from controller options.
		var resolved = new ResolvedServiceConfiguration
		{
			Project = _options.Incus.DefaultProject,
			Network = _options.Incus.DefaultNetwork,
			DeletePolicy = PolicyValues.Delete,
		};

		// Apply ConfigMap defaults first.
		if (defaults.TryGetValue(DefaultsKeys.Project, out var project) && !string.IsNullOrWhiteSpace(project))
		{
			resolved.Project = project;
		}

		if (defaults.TryGetValue(DefaultsKeys.Network, out var network) && !string.IsNullOrWhiteSpace(network))
		{
			resolved.Network = network;
		}

		if (defaults.TryGetValue(DefaultsKeys.DeletePolicy, out var deletePolicy) && !string.IsNullOrWhiteSpace(deletePolicy))
		{
			resolved.DeletePolicy = deletePolicy;
		}
		_logger.LogDebug(
			"Applied ConfigMap defaults for {Namespace}/{Name}: project={Project}, network={Network}, deletePolicy={DeletePolicy}",
			service.Metadata?.NamespaceProperty,
			service.Metadata?.Name,
			resolved.Project,
			resolved.Network,
			resolved.DeletePolicy);

		// Apply Service-level operational overrides second.
		if (annotations.TryGetValue(AnnotationKeys.Project, out var annotatedProject) && !string.IsNullOrWhiteSpace(annotatedProject))
		{
			resolved.Project = annotatedProject;
		}

		if (annotations.TryGetValue(AnnotationKeys.Network, out var annotatedNetwork) && !string.IsNullOrWhiteSpace(annotatedNetwork))
		{
			resolved.Network = annotatedNetwork;
		}

		// VIP is intentionally not parsed from annotations because Incus is the single allocator source of truth.

		if (annotations.TryGetValue(AnnotationKeys.DeletePolicy, out var annotatedDeletePolicy) && !string.IsNullOrWhiteSpace(annotatedDeletePolicy))
		{
			resolved.DeletePolicy = annotatedDeletePolicy;
		}
		_logger.LogDebug(
			"Resolved final config for {Namespace}/{Name}: project={Project}, network={Network}, deletePolicy={DeletePolicy}",
			service.Metadata?.NamespaceProperty,
			service.Metadata?.Name,
			resolved.Project,
			resolved.Network,
			resolved.DeletePolicy);

		return resolved;
	}
}
