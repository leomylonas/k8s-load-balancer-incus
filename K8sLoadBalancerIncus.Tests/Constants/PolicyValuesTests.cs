using K8sLoadBalancerIncus.Controller.Constants;

namespace K8sLoadBalancerIncus.Tests;

public sealed class PolicyValuesTests
{
	[Fact]
	public void Values_AreStable()
	{
		Assert.Equal("delete", PolicyValues.Delete);
		Assert.Equal("retain", PolicyValues.Retain);
	}
}
