using K8sLoadBalancerIncus.Controller.Models;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Contract for Incus OVN load balancer operations.
/// </summary>
public interface IIncusLoadBalancerClient
{
	/// <summary>
	/// Verifies that the Incus API endpoint is reachable and healthy.
	/// </summary>
	/// <param name="cancellationToken">A token used to cancel the request.</param>
	/// <returns>A task representing the asynchronous health-check operation.</returns>
	Task CheckConnectionAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Creates or updates an OVN load balancer to desired state and returns the Incus-assigned VIP.
	/// </summary>
	/// <param name="model">The desired load balancer model.</param>
	/// <param name="cancellationToken">A token used to cancel the request.</param>
	/// <returns>The Incus-assigned load balancer VIP.</returns>
	Task<string> UpsertLoadBalancerAsync(IncusLoadBalancerModel model, CancellationToken cancellationToken);

	/// <summary>
	/// Deletes a load balancer by deterministic name.
	/// </summary>
	/// <param name="project">The Incus project name.</param>
	/// <param name="network">The Incus network name.</param>
	/// <param name="name">The deterministic managed service name key.</param>
	/// <param name="cancellationToken">A token used to cancel the request.</param>
	/// <returns>A task representing the asynchronous operation.</returns>
	Task DeleteLoadBalancerAsync(string project, string network, string name, CancellationToken cancellationToken);
}
