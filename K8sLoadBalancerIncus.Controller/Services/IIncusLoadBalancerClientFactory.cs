namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Creates configured Incus API clients.
/// </summary>
public interface IIncusLoadBalancerClientFactory
{
	/// <summary>
	/// Returns a configured client instance.
	/// </summary>
	/// <returns>A configured Incus load balancer client.</returns>
	IIncusLoadBalancerClient CreateClient();
}
