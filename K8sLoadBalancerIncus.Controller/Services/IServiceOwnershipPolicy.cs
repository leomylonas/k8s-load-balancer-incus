using k8s.Models;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Determines whether a service should be managed by this controller.
/// </summary>
public interface IServiceOwnershipPolicy
{
	/// <summary>
	/// Returns true when the provided service is managed by this controller.
	/// </summary>
	/// <param name="service">The Kubernetes Service under evaluation.</param>
	/// <returns><see langword="true"/> when the service should be managed; otherwise <see langword="false"/>.</returns>
	bool ShouldManage(V1Service service);
}
