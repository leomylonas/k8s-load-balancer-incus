using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Constants;
using K8sLoadBalancerIncus.Controller.Models;
using K8sLoadBalancerIncus.Controller.Services;
using k8s;
using k8s.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Controller.Reconciliation;

/// <summary>
/// Handles full service lifecycle synchronization between Kubernetes and Incus.
/// </summary>
public sealed class IncusLoadBalancerReconciler : IIncusLoadBalancerReconciler
{
	private readonly IKubernetes _kubernetes;
	private readonly ControllerOptions _options;
	private readonly IServiceOwnershipPolicy _ownershipPolicy;
	private readonly IConfigMapDefaultsProvider _defaultsProvider;
	private readonly IServiceAnnotationParser _annotationParser;
	private readonly IBackendNodeSelector _backendNodeSelector;
	private readonly IIncusLoadBalancerClientFactory _incusClientFactory;
	private readonly ILogger<IncusLoadBalancerReconciler> _logger;

	/// <summary>
	/// Creates a service reconciler.
	/// </summary>
	/// <param name="kubernetes">Kubernetes API client.</param>
	/// <param name="options">Bound controller options.</param>
	/// <param name="ownershipPolicy">Service ownership policy.</param>
	/// <param name="defaultsProvider">Defaults provider backed by ConfigMap.</param>
	/// <param name="annotationParser">Service annotation parser.</param>
	/// <param name="backendNodeSelector">Backend node selector.</param>
	/// <param name="incusClientFactory">Factory for Incus API clients.</param>
	/// <param name="logger">Logger instance.</param>
	public IncusLoadBalancerReconciler(
		IKubernetes kubernetes,
		IOptions<ControllerOptions> options,
		IServiceOwnershipPolicy ownershipPolicy,
		IConfigMapDefaultsProvider defaultsProvider,
		IServiceAnnotationParser annotationParser,
		IBackendNodeSelector backendNodeSelector,
		IIncusLoadBalancerClientFactory incusClientFactory,
		ILogger<IncusLoadBalancerReconciler> logger)
	{
		_kubernetes = kubernetes;
		_options = options.Value;
		_ownershipPolicy = ownershipPolicy;
		_defaultsProvider = defaultsProvider;
		_annotationParser = annotationParser;
		_backendNodeSelector = backendNodeSelector;
		_incusClientFactory = incusClientFactory;
		_logger = logger;
	}

	/// <summary>
	/// Reconciles a single Kubernetes Service into Incus load balancer state.
	/// </summary>
	/// <param name="service">The Service to reconcile.</param>
	/// <param name="cancellationToken">A token used to cancel reconciliation.</param>
	/// <returns>A task representing the asynchronous reconciliation operation.</returns>
	public async Task ReconcileServiceAsync(V1Service service, CancellationToken cancellationToken)
	{
		_logger.LogDebug(
			"Starting reconcile for service {Namespace}/{Name} (uid: {Uid})",
			service.Metadata?.NamespaceProperty,
			service.Metadata?.Name,
			service.Metadata?.Uid);

		if (!_ownershipPolicy.ShouldManage(service))
		{
			_logger.LogTrace(
				"Skipping service {Namespace}/{Name} because it is not owned by this controller",
				service.Metadata?.NamespaceProperty,
				service.Metadata?.Name);
			return;
		}

		var defaults = await _defaultsProvider.GetDefaultsAsync(cancellationToken);
		var resolved = _annotationParser.Resolve(service, defaults);
		var incus = _incusClientFactory.CreateClient();
		_logger.LogDebug(
			"Resolved service {Namespace}/{Name} to Incus target {Project}/{Network} with delete policy {DeletePolicy}",
			service.Metadata?.NamespaceProperty,
			service.Metadata?.Name,
			resolved.Project,
			resolved.Network,
			resolved.DeletePolicy);

		// Deletion path runs before add/update path and uses finalizer behavior.
		if (service.Metadata?.DeletionTimestamp is not null)
		{
			_logger.LogInformation(
				"Service {Namespace}/{Name} is deleting; entering finalizer cleanup path",
				service.Metadata?.NamespaceProperty,
				service.Metadata?.Name);
			await HandleDeletionAsync(service, resolved, incus, cancellationToken);
			return;
		}

		await EnsureFinalizerAsync(service, cancellationToken);

		var allNodes = (await _kubernetes.CoreV1.ListNodeAsync(cancellationToken: cancellationToken)).Items;
		var endpointSlices = (await _kubernetes.DiscoveryV1.ListNamespacedEndpointSliceAsync(
			service.Metadata!.NamespaceProperty,
			labelSelector: $"kubernetes.io/service-name={service.Metadata.Name}",
			cancellationToken: cancellationToken)).Items;

		var backends = _backendNodeSelector.SelectEligibleNodes(service, allNodes, endpointSlices);
		_logger.LogDebug(
			"Selected {BackendCount} backend nodes for service {Namespace}/{Name}",
			backends.Count,
			service.Metadata?.NamespaceProperty,
			service.Metadata?.Name);

		var desired = BuildLoadBalancerModel(service, resolved, backends);
		_logger.LogTrace(
			"Built desired Incus LB model {LbName} with {ListenerCount} listeners",
			desired.Name,
			desired.Listeners.Count);

		var vip = await incus.UpsertLoadBalancerAsync(desired, cancellationToken);
		await UpdateServiceStatusVipAsync(service, vip, cancellationToken);

		_logger.LogInformation("Reconciled service {Namespace}/{Name} into Incus LB {LbName} with VIP {Vip}",
			service.Metadata?.NamespaceProperty,
			service.Metadata?.Name,
			desired.Name,
			vip);
	}

	private async Task HandleDeletionAsync(
		V1Service service,
		ResolvedServiceConfiguration resolved,
		IIncusLoadBalancerClient incus,
		CancellationToken cancellationToken)
	{
		var finalizers = service.Metadata?.Finalizers;
		if (finalizers is null || !finalizers.Contains(_options.Finalizer, StringComparer.Ordinal))
		{
			_logger.LogTrace(
				"Service {Namespace}/{Name} missing finalizer {Finalizer}; nothing to clean up",
				service.Metadata?.NamespaceProperty,
				service.Metadata?.Name,
				_options.Finalizer);
			return;
		}

		// Only delete remote resource when policy says so.
		if (string.Equals(resolved.DeletePolicy, PolicyValues.Delete, StringComparison.OrdinalIgnoreCase))
		{
			_logger.LogInformation(
				"Deleting Incus LB for service {Namespace}/{Name} using delete policy {DeletePolicy}",
				service.Metadata?.NamespaceProperty,
				service.Metadata?.Name,
				resolved.DeletePolicy);
			await incus.DeleteLoadBalancerAsync(
				resolved.Project,
				resolved.Network,
				GetDeterministicLbName(service),
				cancellationToken);
		}
		else
		{
			_logger.LogInformation(
				"Retaining Incus LB for service {Namespace}/{Name} due to delete policy {DeletePolicy}",
				service.Metadata?.NamespaceProperty,
				service.Metadata?.Name,
				resolved.DeletePolicy);
		}

		finalizers.Remove(_options.Finalizer);
		await _kubernetes.CoreV1.ReplaceNamespacedServiceAsync(
			service,
			service.Metadata!.Name,
			service.Metadata.NamespaceProperty,
			cancellationToken: cancellationToken);
	}

	private async Task EnsureFinalizerAsync(V1Service service, CancellationToken cancellationToken)
	{
		service.Metadata ??= new V1ObjectMeta();
		service.Metadata.Finalizers ??= new List<string>();

		if (service.Metadata.Finalizers.Contains(_options.Finalizer, StringComparer.Ordinal))
		{
			_logger.LogTrace(
				"Service {Namespace}/{Name} already has finalizer {Finalizer}",
				service.Metadata?.NamespaceProperty,
				service.Metadata?.Name,
				_options.Finalizer);
			return;
		}

		// Add finalizer before provisioning to guarantee cleanup opportunity.
		service.Metadata.Finalizers.Add(_options.Finalizer);
		if (string.IsNullOrWhiteSpace(service.Metadata.Name) || string.IsNullOrWhiteSpace(service.Metadata.NamespaceProperty))
		{
			throw new InvalidOperationException("Service metadata name and namespace are required to persist finalizer updates.");
		}
		var serviceName = service.Metadata.Name;
		var serviceNamespace = service.Metadata.NamespaceProperty;
		_logger.LogDebug(
			"Adding finalizer {Finalizer} to service {Namespace}/{Name}",
			_options.Finalizer,
			serviceNamespace,
			serviceName);
		await _kubernetes.CoreV1.ReplaceNamespacedServiceAsync(
			service,
			serviceName,
			serviceNamespace,
			cancellationToken: cancellationToken);
	}

	private async Task UpdateServiceStatusVipAsync(V1Service service, string vip, CancellationToken cancellationToken)
	{
		service.Status ??= new V1ServiceStatus();
		service.Status.LoadBalancer ??= new V1LoadBalancerStatus();
		service.Status.LoadBalancer.Ingress =
		[
			new V1LoadBalancerIngress
			{
				Ip = vip,
			},
		];

		await _kubernetes.CoreV1.ReplaceNamespacedServiceStatusAsync(
			service,
			service.Metadata!.Name,
			service.Metadata.NamespaceProperty,
			cancellationToken: cancellationToken);
		_logger.LogDebug(
			"Updated service status VIP for {Namespace}/{Name} to {Vip}",
			service.Metadata.NamespaceProperty,
			service.Metadata.Name,
			vip);
	}

	private static IncusLoadBalancerModel BuildLoadBalancerModel(
		V1Service service,
		ResolvedServiceConfiguration resolved,
		IReadOnlyCollection<V1Node> selectedNodes)
	{
		var listeners = new List<IncusListenerModel>();

		foreach (var port in service.Spec?.Ports ?? [])
		{
			if (port.NodePort is null || port.NodePort <= 0)
			{
				continue;
			}

			if (!string.Equals(port.Protocol, "TCP", StringComparison.OrdinalIgnoreCase) &&
				!string.Equals(port.Protocol, "UDP", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			// Build backend targets in NodeIP:NodePort form.
			var backends = selectedNodes
				.Select(node => GetNodeAddress(node))
				.Where(ip => !string.IsNullOrWhiteSpace(ip))
				.Select(ip => $"{ip}:{port.NodePort}")
				.ToList();

			listeners.Add(new IncusListenerModel
			{
				Protocol = port.Protocol!.ToLowerInvariant(),
				Port = port.Port,
				Backends = backends,
			});
		}

		return new IncusLoadBalancerModel
		{
			Name = GetDeterministicLbName(service),
			Project = resolved.Project,
			Network = resolved.Network,
			Listeners = listeners,
		};
	}

	private static string GetDeterministicLbName(V1Service service)
	{
		var uid = service.Metadata?.Uid ?? "unknown";
		return $"k8s-svc-{uid}";
	}

	private static string? GetNodeAddress(V1Node node)
	{
		// Prioritize internal node IP to mirror standard cloud controller behavior.
		var internalAddress = node.Status?.Addresses?.FirstOrDefault(a => string.Equals(a.Type, "InternalIP", StringComparison.OrdinalIgnoreCase));
		return internalAddress?.Address;
	}
}
