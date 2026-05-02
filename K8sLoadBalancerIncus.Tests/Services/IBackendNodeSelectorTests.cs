using K8sLoadBalancerIncus.Controller.Services;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IBackendNodeSelectorTests
{
	[Fact]
	public void Interface_ContainsExpectedMethod()
	{
		Assert.NotNull(typeof(IBackendNodeSelector).GetMethod("SelectEligibleNodes"));
	}
}
