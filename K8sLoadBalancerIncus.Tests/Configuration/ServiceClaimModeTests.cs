using K8sLoadBalancerIncus.Controller.Configuration;

namespace K8sLoadBalancerIncus.Tests;

public sealed class ServiceClaimModeTests
{
	[Fact]
	public void Enum_ContainsExpectedValues()
	{
		Assert.Contains(ServiceClaimMode.ClassOnly, Enum.GetValues<ServiceClaimMode>());
		Assert.Contains(ServiceClaimMode.All, Enum.GetValues<ServiceClaimMode>());
	}
}
