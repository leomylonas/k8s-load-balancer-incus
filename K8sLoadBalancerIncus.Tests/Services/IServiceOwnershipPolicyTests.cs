using K8sLoadBalancerIncus.Controller.Services;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IServiceOwnershipPolicyTests
{
	[Fact]
	public void Interface_ContainsExpectedMethod()
	{
		Assert.NotNull(typeof(IServiceOwnershipPolicy).GetMethod("ShouldManage"));
	}
}
