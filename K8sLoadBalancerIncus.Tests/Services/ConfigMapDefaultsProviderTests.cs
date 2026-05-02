using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Services;
using k8s;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace K8sLoadBalancerIncus.Tests;

public sealed class ConfigMapDefaultsProviderTests
{
	[Fact]
	public async Task GetDefaultsAsync_ReturnsEmptyDefaults_WhenReadFails()
	{
		var k8s = new Mock<IKubernetes>();

		var options = Options.Create(new ControllerOptions
		{
			DefaultsConfigMapName = "cfg",
			DefaultsConfigMapNamespace = "ns",
		});

		var provider = new ConfigMapDefaultsProvider(k8s.Object, options, NullLogger<ConfigMapDefaultsProvider>.Instance);
		var result = await provider.GetDefaultsAsync(CancellationToken.None);

		Assert.Empty(result);
	}
}
