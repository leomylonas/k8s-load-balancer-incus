using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IncusLoadBalancerClientFactoryTests
{
	[Fact]
	public void CreateClient_Throws_WhenCertificateFilesMissing()
	{
		var options = Options.Create(new ControllerOptions
		{
			Incus = new IncusOptions
			{
				ApiEndpoint = "https://incus.example:8443",
				CaCertificatePath = "/nope/ca.crt",
				ServerCertificatePath = "/nope/server.crt",
				ClientCertificatePath = "/nope/tls.crt",
				ClientKeyPath = "/nope/tls.key",
			},
		});

		var factory = new IncusLoadBalancerClientFactory(options, NullLoggerFactory.Instance);
		Assert.ThrowsAny<Exception>(() => factory.CreateClient());
	}
}
