using K8sLoadBalancerIncus.Controller.Reconciliation;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IIncusLoadBalancerReconcilerTests
{
	[Fact]
	public void Interface_ContainsExpectedMethod()
	{
		var method = typeof(IIncusLoadBalancerReconciler).GetMethod("ReconcileServiceAsync");
		Assert.NotNull(method);
	}
}
