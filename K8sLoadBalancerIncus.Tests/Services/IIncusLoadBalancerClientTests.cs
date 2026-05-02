using K8sLoadBalancerIncus.Controller.Services;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IIncusLoadBalancerClientTests
{
	[Fact]
	public void Interface_ContainsExpectedMethods()
	{
		Assert.NotNull(typeof(IIncusLoadBalancerClient).GetMethod("CheckConnectionAsync"));
		Assert.NotNull(typeof(IIncusLoadBalancerClient).GetMethod("UpsertLoadBalancerAsync"));
		Assert.NotNull(typeof(IIncusLoadBalancerClient).GetMethod("DeleteLoadBalancerAsync"));
	}
}
