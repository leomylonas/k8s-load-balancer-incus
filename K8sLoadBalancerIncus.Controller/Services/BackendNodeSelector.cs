using k8s.Models;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Implements backend node filtering based on readiness and endpoint locality.
/// </summary>
public sealed class BackendNodeSelector : IBackendNodeSelector
{
	/// <summary>
	/// Selects backend-eligible nodes for the provided Service.
	/// </summary>
	/// <param name="service">The target Kubernetes Service.</param>
	/// <param name="allNodes">All cluster nodes.</param>
	/// <param name="endpointSlices">Endpoint slices associated with the Service.</param>
	/// <returns>A filtered collection of backend-eligible nodes.</returns>
	public IReadOnlyCollection<V1Node> SelectEligibleNodes(V1Service service, IEnumerable<V1Node> allNodes, IEnumerable<V1EndpointSlice> endpointSlices)
	{
		// Baseline eligibility requires nodes to be ready and not in deletion.
		var eligible = allNodes.Where(IsReadyAndActive).ToList();

		// Cluster traffic policy uses all baseline-eligible nodes.
		if (!string.Equals(service.Spec?.ExternalTrafficPolicy, "Local", StringComparison.OrdinalIgnoreCase))
		{
			return eligible;
		}

		// Local policy requires a local endpoint on the node.
		var endpointNodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (var slice in endpointSlices)
		{
			if (slice.Endpoints is null)
			{
				continue;
			}

			foreach (var endpoint in slice.Endpoints)
			{
				// Only ready endpoints can contribute locality.
				if (endpoint.Conditions?.Ready != true)
				{
					continue;
				}

				if (!string.IsNullOrWhiteSpace(endpoint.NodeName))
				{
					endpointNodes.Add(endpoint.NodeName);
				}
			}
		}

		return eligible
			.Where(node => !string.IsNullOrWhiteSpace(node.Metadata?.Name) && endpointNodes.Contains(node.Metadata.Name))
			.ToList();
	}

	private static bool IsReadyAndActive(V1Node node)
	{
		if (node.Metadata?.DeletionTimestamp is not null)
		{
			return false;
		}

		var readyCondition = node.Status?.Conditions?.FirstOrDefault(c => string.Equals(c.Type, "Ready", StringComparison.OrdinalIgnoreCase));
		return string.Equals(readyCondition?.Status, "True", StringComparison.OrdinalIgnoreCase);
	}
}
