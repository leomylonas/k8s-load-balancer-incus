using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Services;
using k8s.Models;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Tests;

public sealed class ServiceOwnershipPolicyClassTests
{
	[Fact]
	public void ShouldManage_ReturnsFalse_ForNonLoadBalancerService()
	{
		var policy = new ServiceOwnershipPolicy(Options.Create(new ControllerOptions()));
		var service = new V1Service { Spec = new V1ServiceSpec { Type = "ClusterIP" } };
		Assert.False(policy.ShouldManage(service));
	}
}
