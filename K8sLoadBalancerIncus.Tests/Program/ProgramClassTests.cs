using K8sLoadBalancerIncus.Controller;

namespace K8sLoadBalancerIncus.Tests;

public sealed class ProgramClassTests
{
	[Fact]
	public void ProgramType_IsPresent()
	{
		Assert.NotNull(typeof(Program));
	}
}
