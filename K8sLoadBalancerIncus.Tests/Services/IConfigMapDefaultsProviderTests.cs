using K8sLoadBalancerIncus.Controller.Services;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IConfigMapDefaultsProviderTests
{
	[Fact]
	public void Interface_ContainsExpectedMethod()
	{
		Assert.NotNull(typeof(IConfigMapDefaultsProvider).GetMethod("GetDefaultsAsync"));
	}
}
