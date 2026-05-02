using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Services;
using k8s.Models;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Tests;

public sealed class ServiceAnnotationParserClassTests
{
	[Fact]
	public void Resolve_UsesControllerDefaults_WhenNoOverrides()
	{
		var parser = new ServiceAnnotationParser(Options.Create(new ControllerOptions
		{
			Incus = new IncusOptions
			{
				DefaultProject = "p",
				DefaultNetwork = "n",
			},
		}));

		var resolved = parser.Resolve(new V1Service { Metadata = new V1ObjectMeta() }, new Dictionary<string, string>());
		Assert.Equal("p", resolved.Project);
		Assert.Equal("n", resolved.Network);
	}
}
