using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Reconciliation;
using K8sLoadBalancerIncus.Controller.Services;
using k8s;
using k8s.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace K8sLoadBalancerIncus.Tests;

public sealed class IncusLoadBalancerReconcilerTests
{
	[Fact]
	public async Task ReconcileServiceAsync_ReturnsEarly_WhenServiceNotOwned()
	{
		var kubernetes = new Mock<IKubernetes>(MockBehavior.Strict);
		var ownership = new Mock<IServiceOwnershipPolicy>();
		ownership.Setup(x => x.ShouldManage(It.IsAny<V1Service>())).Returns(false);

		var defaults = new Mock<IConfigMapDefaultsProvider>(MockBehavior.Strict);
		var parser = new Mock<IServiceAnnotationParser>(MockBehavior.Strict);
		var selector = new Mock<IBackendNodeSelector>(MockBehavior.Strict);
		var factory = new Mock<IIncusLoadBalancerClientFactory>(MockBehavior.Strict);

		var reconciler = new IncusLoadBalancerReconciler(
			kubernetes.Object,
			Options.Create(new ControllerOptions()),
			ownership.Object,
			defaults.Object,
			parser.Object,
			selector.Object,
			factory.Object,
			NullLogger<IncusLoadBalancerReconciler>.Instance);

		await reconciler.ReconcileServiceAsync(new V1Service { Spec = new V1ServiceSpec { Type = "LoadBalancer" } }, CancellationToken.None);

		ownership.Verify(x => x.ShouldManage(It.IsAny<V1Service>()), Times.Once);
	}
}
