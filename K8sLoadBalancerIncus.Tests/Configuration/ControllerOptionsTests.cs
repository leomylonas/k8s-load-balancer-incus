using K8sLoadBalancerIncus.Controller.Configuration;

namespace K8sLoadBalancerIncus.Tests;

public sealed class ControllerOptionsTests
{
	[Fact]
	public void Defaults_AreInitialized()
	{
		var options = new ControllerOptions();

		Assert.Equal(ServiceClaimMode.ClassOnly, options.ServiceClaimMode);
		Assert.Equal("incus.ovn/load-balancer", options.LoadBalancerClass);
		Assert.Equal("incus.ovn/load-balancer-finalizer", options.Finalizer);
		Assert.Equal(60, options.ReconcileIntervalSeconds);
		Assert.Empty(options.WatchedNamespaces);
		Assert.NotNull(options.Incus);
	}

	[Fact]
	public void IncusDefaults_AreInitialized()
	{
		var options = new IncusOptions();

		Assert.Equal("https://incus.example:8443", options.ApiEndpoint);
		Assert.Equal("default", options.DefaultProject);
		Assert.Equal("ovn", options.DefaultNetwork);
		Assert.Equal("/var/run/secrets/incus/tls.crt", options.ClientCertificatePath);
	}
}
