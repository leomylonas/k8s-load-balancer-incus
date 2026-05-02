using K8sLoadBalancerIncus.Controller.Constants;

namespace K8sLoadBalancerIncus.Tests;

public sealed class AnnotationKeysTests
{
	[Fact]
	public void Keys_UseExpectedPrefix()
	{
		Assert.StartsWith("incus.ovn/", AnnotationKeys.Project, StringComparison.Ordinal);
		Assert.StartsWith("incus.ovn/", AnnotationKeys.Network, StringComparison.Ordinal);
		Assert.StartsWith("incus.ovn/", AnnotationKeys.DeletePolicy, StringComparison.Ordinal);
	}
}
