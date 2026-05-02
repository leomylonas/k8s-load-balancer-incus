using K8sLoadBalancerIncus.Controller.Services;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IIncusLoadBalancerClientFactoryTests
{
	[Fact]
	public void Interface_ContainsExpectedMethod()
	{
		Assert.NotNull(typeof(IIncusLoadBalancerClientFactory).GetMethod("CreateClient"));
	}
}
