using K8sLoadBalancerIncus.Controller;
using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Services;
using k8s;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace K8sLoadBalancerIncus.Tests;

public sealed class StartupDiagnosticsServiceTests
{
	[Fact]
	public async Task StartAndStop_CompleteSuccessfully()
	{
		var options = Options.Create(new ControllerOptions());
		var kubernetes = new Mock<IKubernetes>(MockBehavior.Strict);
		kubernetes.SetupGet(client => client.BaseUri).Returns(new Uri("https://kubernetes.default.svc"));

		var service = new StartupDiagnosticsService(NullLogger<StartupDiagnosticsService>.Instance, options, kubernetes.Object);

		await service.StartAsync(CancellationToken.None);
		await service.StopAsync(CancellationToken.None);
	}

	[Fact]
	public async Task IncusConnectivityStartupCheckService_StartAsync_CallsConnectionCheck()
	{
		var incusClient = new Mock<IIncusLoadBalancerClient>(MockBehavior.Strict);
		incusClient
			.Setup(client => client.CheckConnectionAsync(It.IsAny<CancellationToken>()))
			.Returns(Task.CompletedTask);

		var factory = new Mock<IIncusLoadBalancerClientFactory>(MockBehavior.Strict);
		factory
			.Setup(clientFactory => clientFactory.CreateClient())
			.Returns(incusClient.Object);

		var service = new IncusConnectivityStartupCheckService(
			NullLogger<IncusConnectivityStartupCheckService>.Instance,
			factory.Object);

		await service.StartAsync(CancellationToken.None);
		await service.StopAsync(CancellationToken.None);

		incusClient.Verify(client => client.CheckConnectionAsync(It.IsAny<CancellationToken>()), Times.Once);
		factory.Verify(clientFactory => clientFactory.CreateClient(), Times.Once);
	}
}
