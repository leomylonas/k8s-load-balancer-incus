using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Reconciliation;
using k8s;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace K8sLoadBalancerIncus.Tests;

public sealed class KubernetesReconcileWorkerTests
{
	[Fact]
	public void Constructor_AcceptsDependencies()
	{
		var worker = new KubernetesReconcileWorker(
			new Mock<IKubernetes>(MockBehavior.Strict).Object,
			new Mock<IIncusLoadBalancerReconciler>(MockBehavior.Strict).Object,
			Options.Create(new ControllerOptions()),
			NullLogger<KubernetesReconcileWorker>.Instance);

		Assert.NotNull(worker);
	}
}
