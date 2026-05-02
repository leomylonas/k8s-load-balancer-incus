using System.Collections.Concurrent;
using System.Threading.Channels;
using K8sLoadBalancerIncus.Controller.Configuration;
using k8s;
using k8s.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Controller.Reconciliation;

/// <summary>
/// Reconciles Services using Kubernetes watch events plus periodic full-resync safety checks.
/// </summary>
public sealed class KubernetesReconcileWorker : BackgroundService
{
	private const string EndpointSliceServiceNameLabel = "kubernetes.io/service-name";

	private readonly IKubernetes _kubernetes;
	private readonly IIncusLoadBalancerReconciler _reconciler;
	private readonly ControllerOptions _options;
	private readonly ILogger<KubernetesReconcileWorker> _logger;
	private readonly Channel<ReconcileWorkItem> _workQueue;
	private readonly ConcurrentDictionary<string, byte> _pendingServiceKeys;
	private readonly HashSet<string>? _watchedNamespaces;

	/// <summary>
	/// Creates the reconcile worker.
	/// </summary>
	/// <param name="kubernetes">Kubernetes API client.</param>
	/// <param name="reconciler">Service reconciler instance.</param>
	/// <param name="options">Bound controller options.</param>
	/// <param name="logger">Logger instance.</param>
	public KubernetesReconcileWorker(
		IKubernetes kubernetes,
		IIncusLoadBalancerReconciler reconciler,
		IOptions<ControllerOptions> options,
		ILogger<KubernetesReconcileWorker> logger)
	{
		_kubernetes = kubernetes;
		_reconciler = reconciler;
		_options = options.Value;
		_logger = logger;
		_workQueue = Channel.CreateUnbounded<ReconcileWorkItem>();
		_pendingServiceKeys = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
		_watchedNamespaces = BuildWatchedNamespacesSet(_options.WatchedNamespaces);
	}

	/// <summary>
	/// Runs watch loops and a work queue processor for event-driven reconciliation.
	/// </summary>
	/// <param name="stoppingToken">Token used to stop the background loop.</param>
	/// <returns>A task representing the running background operation.</returns>
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		_logger.LogInformation(
			"Starting reconcile worker with namespace scope {NamespaceScope} and periodic resync interval {IntervalSeconds}s",
			_watchedNamespaces is null ? "<all>" : string.Join(",", _watchedNamespaces),
			_options.ReconcileIntervalSeconds);

		// Ensure existing resources are reconciled at startup before watch events arrive.
		EnqueueFullResync();

		var processorTask = ProcessWorkQueueAsync(stoppingToken);
		var serviceWatchTask = RunServiceWatchLoopAsync(stoppingToken);
		var nodeWatchTask = RunNodeWatchLoopAsync(stoppingToken);
		var endpointSliceWatchTask = RunEndpointSliceWatchLoopAsync(stoppingToken);
		var periodicResyncTask = RunPeriodicResyncLoopAsync(stoppingToken);

		await Task.WhenAll(processorTask, serviceWatchTask, nodeWatchTask, endpointSliceWatchTask, periodicResyncTask);
	}

	private async Task ProcessWorkQueueAsync(CancellationToken cancellationToken)
	{
		while (!cancellationToken.IsCancellationRequested)
		{
			var item = await _workQueue.Reader.ReadAsync(cancellationToken);
			_logger.LogDebug("Dequeued work item of kind {WorkKind}", item.Kind);

			if (item.Kind == ReconcileWorkKind.FullResync)
			{
				_logger.LogInformation("Processing full resync work item");
				await EnqueueAllServicesAsync(cancellationToken);
				continue;
			}

			var key = item.GetServiceKey();
			try
			{
				var service = await _kubernetes.CoreV1.ReadNamespacedServiceAsync(
					item.ServiceName!,
					item.ServiceNamespace!,
					cancellationToken: cancellationToken);

				_logger.LogDebug("Reconciling service from queue {Namespace}/{Name}", item.ServiceNamespace, item.ServiceName);
				await _reconciler.ReconcileServiceAsync(service, cancellationToken);
			}
			catch (Exception ex)
			{
				// Deleted services may disappear between event enqueue and processing; treat as benign.
				_logger.LogDebug(ex, "Service work item {ServiceKey} could not be processed", key);
			}
			finally
			{
				if (key is not null)
				{
					_pendingServiceKeys.TryRemove(key, out _);
				}
			}
		}
	}

	private async Task RunServiceWatchLoopAsync(CancellationToken cancellationToken)
	{
		if (_watchedNamespaces is not null)
		{
			_logger.LogInformation("Starting namespaced Service watch loops for {NamespaceCount} namespace(s)", _watchedNamespaces.Count);
			var tasks = _watchedNamespaces.Select(ns => RunNamespacedServiceWatchLoopAsync(ns, cancellationToken));
			await Task.WhenAll(tasks);
			return;
		}

		_logger.LogInformation("Starting cluster-wide Service watch loop");
		while (!cancellationToken.IsCancellationRequested)
		{
			var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

			try
			{
				using var watcher = _kubernetes.CoreV1.WatchListServiceForAllNamespaces(
					onEvent: (_, service) =>
					{
						_logger.LogTrace("Service watch event received for {Namespace}/{Name}", service.Metadata?.NamespaceProperty, service.Metadata?.Name);
						EnqueueService(service);
					},
					onError: ex =>
					{
						_logger.LogWarning(ex, "Service watch loop error; restarting watch");
						closed.TrySetResult();
					},
					onClosed: () => closed.TrySetResult());

				using var registration = cancellationToken.Register(() => closed.TrySetCanceled(cancellationToken));
				await closed.Task;
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex)
			{
				_logger.LogWarning(ex, "Service watch loop failure; retrying shortly");
			}

			await DelayBeforeWatchRestartAsync(cancellationToken);
		}
	}

	private async Task RunNamespacedServiceWatchLoopAsync(string namespaceName, CancellationToken cancellationToken)
	{
		_logger.LogInformation("Starting Service watch loop for namespace {Namespace}", namespaceName);
		while (!cancellationToken.IsCancellationRequested)
		{
			var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

			try
			{
				using var watcher = _kubernetes.CoreV1.WatchListNamespacedService(
					namespaceName,
					onEvent: (_, service) =>
					{
						_logger.LogTrace("Service watch event received for {Namespace}/{Name}", service.Metadata?.NamespaceProperty, service.Metadata?.Name);
						EnqueueService(service);
					},
					onError: ex =>
					{
						_logger.LogWarning(ex, "Service watch loop error for namespace {Namespace}; restarting watch", namespaceName);
						closed.TrySetResult();
					},
					onClosed: () => closed.TrySetResult());

				using var registration = cancellationToken.Register(() => closed.TrySetCanceled(cancellationToken));
				await closed.Task;
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex)
			{
				_logger.LogWarning(ex, "Service watch loop failure for namespace {Namespace}; retrying shortly", namespaceName);
			}

			await DelayBeforeWatchRestartAsync(cancellationToken);
		}
	}

	private async Task RunNodeWatchLoopAsync(CancellationToken cancellationToken)
	{
		_logger.LogInformation("Starting cluster-wide Node watch loop");
		while (!cancellationToken.IsCancellationRequested)
		{
			var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

			try
			{
				using var watcher = _kubernetes.CoreV1.WatchListNode(
					onEvent: (_, node) =>
					{
						_logger.LogDebug("Node watch event received for {NodeName}; scheduling full resync", node.Metadata?.Name);
						EnqueueFullResync();
					},
					onError: ex =>
					{
						_logger.LogWarning(ex, "Node watch loop error; restarting watch");
						closed.TrySetResult();
					},
					onClosed: () => closed.TrySetResult());

				using var registration = cancellationToken.Register(() => closed.TrySetCanceled(cancellationToken));
				await closed.Task;
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex)
			{
				_logger.LogWarning(ex, "Node watch loop failure; retrying shortly");
			}

			await DelayBeforeWatchRestartAsync(cancellationToken);
		}
	}

	private async Task RunEndpointSliceWatchLoopAsync(CancellationToken cancellationToken)
	{
		if (_watchedNamespaces is not null)
		{
			_logger.LogInformation("Starting namespaced EndpointSlice watch loops for {NamespaceCount} namespace(s)", _watchedNamespaces.Count);
			var tasks = _watchedNamespaces.Select(ns => RunNamespacedEndpointSliceWatchLoopAsync(ns, cancellationToken));
			await Task.WhenAll(tasks);
			return;
		}

		_logger.LogInformation("Starting cluster-wide EndpointSlice watch loop");
		while (!cancellationToken.IsCancellationRequested)
		{
			var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

			try
			{
				using var watcher = _kubernetes.DiscoveryV1.WatchListEndpointSliceForAllNamespaces(
					onEvent: (_, endpointSlice) =>
					{
						var serviceNamespace = endpointSlice.Metadata?.NamespaceProperty;
						var labels = endpointSlice.Metadata?.Labels;
						if (string.IsNullOrWhiteSpace(serviceNamespace) || labels is null)
						{
							return;
						}

						if (labels.TryGetValue(EndpointSliceServiceNameLabel, out var serviceName) && !string.IsNullOrWhiteSpace(serviceName))
						{
							EnqueueService(serviceNamespace, serviceName);
							_logger.LogTrace("EndpointSlice event enqueued service {Namespace}/{Name}", serviceNamespace, serviceName);
						}
					},
					onError: ex =>
					{
						_logger.LogWarning(ex, "EndpointSlice watch loop error; restarting watch");
						closed.TrySetResult();
					},
					onClosed: () => closed.TrySetResult());

				using var registration = cancellationToken.Register(() => closed.TrySetCanceled(cancellationToken));
				await closed.Task;
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex)
			{
				_logger.LogWarning(ex, "EndpointSlice watch loop failure; retrying shortly");
			}

			await DelayBeforeWatchRestartAsync(cancellationToken);
		}
	}

	private async Task RunNamespacedEndpointSliceWatchLoopAsync(string namespaceName, CancellationToken cancellationToken)
	{
		_logger.LogInformation("Starting EndpointSlice watch loop for namespace {Namespace}", namespaceName);
		while (!cancellationToken.IsCancellationRequested)
		{
			var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

			try
			{
				using var watcher = _kubernetes.DiscoveryV1.WatchListNamespacedEndpointSlice(
					namespaceName,
					onEvent: (_, endpointSlice) =>
					{
						var labels = endpointSlice.Metadata?.Labels;
						if (labels is null)
						{
							return;
						}

						if (labels.TryGetValue(EndpointSliceServiceNameLabel, out var serviceName) && !string.IsNullOrWhiteSpace(serviceName))
						{
							EnqueueService(namespaceName, serviceName);
							_logger.LogTrace("EndpointSlice event enqueued service {Namespace}/{Name}", namespaceName, serviceName);
						}
					},
					onError: ex =>
					{
						_logger.LogWarning(ex, "EndpointSlice watch loop error for namespace {Namespace}; restarting watch", namespaceName);
						closed.TrySetResult();
					},
					onClosed: () => closed.TrySetResult());

				using var registration = cancellationToken.Register(() => closed.TrySetCanceled(cancellationToken));
				await closed.Task;
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex)
			{
				_logger.LogWarning(ex, "EndpointSlice watch loop failure for namespace {Namespace}; retrying shortly", namespaceName);
			}

			await DelayBeforeWatchRestartAsync(cancellationToken);
		}
	}

	private async Task RunPeriodicResyncLoopAsync(CancellationToken cancellationToken)
	{
		while (!cancellationToken.IsCancellationRequested)
		{
			await Task.Delay(TimeSpan.FromSeconds(_options.ReconcileIntervalSeconds), cancellationToken);
			_logger.LogInformation("Periodic resync interval elapsed; scheduling full resync");
			EnqueueFullResync();
		}
	}

	private async Task EnqueueAllServicesAsync(CancellationToken cancellationToken)
	{
		try
		{
			if (_watchedNamespaces is null)
			{
				var services = await _kubernetes.CoreV1.ListServiceForAllNamespacesAsync(cancellationToken: cancellationToken);
				_logger.LogInformation("Full resync listed {ServiceCount} service(s) across all namespaces", services.Items.Count);
				foreach (var service in services.Items)
				{
					EnqueueService(service);
				}
			}
			else
			{
				foreach (var namespaceName in _watchedNamespaces)
				{
					var services = await _kubernetes.CoreV1.ListNamespacedServiceAsync(namespaceName, cancellationToken: cancellationToken);
					_logger.LogInformation("Full resync listed {ServiceCount} service(s) in namespace {Namespace}", services.Items.Count, namespaceName);
					foreach (var service in services.Items)
					{
						EnqueueService(service);
					}
				}
			}
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to list services for full resync");
		}
	}

	private void EnqueueService(V1Service service)
	{
		var serviceNamespace = service.Metadata?.NamespaceProperty;
		var serviceName = service.Metadata?.Name;
		if (string.IsNullOrWhiteSpace(serviceNamespace) || string.IsNullOrWhiteSpace(serviceName))
		{
			return;
		}

		EnqueueService(serviceNamespace, serviceName);
	}

	private void EnqueueService(string serviceNamespace, string serviceName)
	{
		if (!IsWatchedNamespace(serviceNamespace))
		{
			_logger.LogTrace("Skipping enqueue for out-of-scope namespace service {Namespace}/{Name}", serviceNamespace, serviceName);
			return;
		}

		var key = BuildServiceKey(serviceNamespace, serviceName);
		if (!_pendingServiceKeys.TryAdd(key, 0))
		{
			_logger.LogTrace("Skipping duplicate pending work item for service {ServiceKey}", key);
			return;
		}

		_logger.LogDebug("Enqueueing service work item {ServiceKey}", key);
		_workQueue.Writer.TryWrite(ReconcileWorkItem.ForService(serviceNamespace, serviceName));
	}

	private void EnqueueFullResync()
	{
		_logger.LogDebug("Enqueueing full resync work item");
		_workQueue.Writer.TryWrite(ReconcileWorkItem.ForFullResync());
	}

	private static string BuildServiceKey(string serviceNamespace, string serviceName)
	{
		return $"{serviceNamespace}/{serviceName}";
	}

	private bool IsWatchedNamespace(string serviceNamespace)
	{
		return _watchedNamespaces is null || _watchedNamespaces.Contains(serviceNamespace);
	}

	private static HashSet<string>? BuildWatchedNamespacesSet(IEnumerable<string> namespaces)
	{
		var normalized = namespaces
			.Where(ns => !string.IsNullOrWhiteSpace(ns))
			.Select(ns => ns.Trim())
			.Where(ns => ns.Length > 0)
			.ToHashSet(StringComparer.Ordinal);

		return normalized.Count == 0 ? null : normalized;
	}

	private static Task DelayBeforeWatchRestartAsync(CancellationToken cancellationToken)
	{
		return Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
	}

	private readonly record struct ReconcileWorkItem(ReconcileWorkKind Kind, string? ServiceNamespace, string? ServiceName)
	{
		public static ReconcileWorkItem ForService(string serviceNamespace, string serviceName)
		{
			return new ReconcileWorkItem(ReconcileWorkKind.Service, serviceNamespace, serviceName);
		}

		public static ReconcileWorkItem ForFullResync()
		{
			return new ReconcileWorkItem(ReconcileWorkKind.FullResync, null, null);
		}

		public string? GetServiceKey()
		{
			if (Kind != ReconcileWorkKind.Service || string.IsNullOrWhiteSpace(ServiceNamespace) || string.IsNullOrWhiteSpace(ServiceName))
			{
				return null;
			}

			return BuildServiceKey(ServiceNamespace, ServiceName);
		}
	}

	private enum ReconcileWorkKind
	{
		Service,
		FullResync,
	}
}
