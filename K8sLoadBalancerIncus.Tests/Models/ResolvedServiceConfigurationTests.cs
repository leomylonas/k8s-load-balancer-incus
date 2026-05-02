using K8sLoadBalancerIncus.Controller.Models;

namespace K8sLoadBalancerIncus.Tests;

public sealed class ResolvedServiceConfigurationTests
{
	[Fact]
	public void Model_InitializesWithDeletePolicy()
	{
		var model = new ResolvedServiceConfiguration();
		Assert.Equal("delete", model.DeletePolicy);
	}
}
