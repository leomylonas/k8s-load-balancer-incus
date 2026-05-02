using k8s.Models;

namespace K8sLoadBalancerIncus.Controller.Reconciliation;

/// <summary>
/// Reconciles Kubernetes resources into Incus load balancer state.
/// </summary>
public interface IIncusLoadBalancerReconciler
{
	/// <summary>
	/// Reconciles a single service.
	/// </summary>
	/// <param name="service">The service to reconcile.</param>
	/// <param name="cancellationToken">A token used to cancel reconciliation.</param>
	/// <returns>A task representing the asynchronous reconciliation operation.</returns>
	Task ReconcileServiceAsync(V1Service service, CancellationToken cancellationToken);
}
