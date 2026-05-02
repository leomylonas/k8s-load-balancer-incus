using k8s.Models;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Selects nodes eligible to serve backend traffic for a service.
/// </summary>
public interface IBackendNodeSelector
{
	/// <summary>
	/// Returns eligible backend nodes based on node state and traffic policy.
	/// </summary>
	/// <param name="service">The service whose backend candidates are being evaluated.</param>
	/// <param name="allNodes">All cluster nodes.</param>
	/// <param name="endpointSlices">Endpoint slices associated with the service.</param>
	/// <returns>A collection of nodes eligible to be used as backends.</returns>
	IReadOnlyCollection<V1Node> SelectEligibleNodes(V1Service service, IEnumerable<V1Node> allNodes, IEnumerable<V1EndpointSlice> endpointSlices);
}
