namespace K8sLoadBalancerIncus.Controller.Configuration;

/// <summary>
/// Defines which Kubernetes LoadBalancer services are owned by this controller.
/// </summary>
public enum ServiceClaimMode
{
	/// <summary>
	/// Reconcile only services whose load balancer class matches the configured class name.
	/// </summary>
	ClassOnly = 0,

	/// <summary>
	/// Reconcile all Kubernetes services with <c>spec.type=LoadBalancer</c>.
	/// </summary>
	All = 1,
}
