using K8sLoadBalancerIncus.Controller.Services;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IServiceAnnotationParserTests
{
	[Fact]
	public void Interface_ContainsExpectedMethod()
	{
		Assert.NotNull(typeof(IServiceAnnotationParser).GetMethod("Resolve"));
	}
}
