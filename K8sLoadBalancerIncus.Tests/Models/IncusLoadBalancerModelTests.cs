using K8sLoadBalancerIncus.Controller.Models;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IncusLoadBalancerModelTests
{
	[Fact]
	public void Model_InitializesCollections()
	{
		var model = new IncusLoadBalancerModel();
		var listener = new IncusListenerModel();

		Assert.NotNull(model.Listeners);
		Assert.NotNull(listener.Backends);
	}
}
