using K8sLoadBalancerIncus.Controller.Constants;

namespace K8sLoadBalancerIncus.Tests;

public sealed class DefaultsKeysTests
{
	[Fact]
	public void Keys_AreStable()
	{
		Assert.Equal("project", DefaultsKeys.Project);
		Assert.Equal("network", DefaultsKeys.Network);
		Assert.Equal("deletePolicy", DefaultsKeys.DeletePolicy);
	}
}
