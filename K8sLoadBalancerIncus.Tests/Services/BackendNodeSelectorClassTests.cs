using K8sLoadBalancerIncus.Controller.Services;
using k8s.Models;

namespace K8sLoadBalancerIncus.Tests;

public sealed class BackendNodeSelectorClassTests
{
	[Fact]
	public void SelectEligibleNodes_ReturnsClusterEligibleNodes_ForClusterPolicy()
	{
		var selector = new BackendNodeSelector();
		var service = new V1Service { Spec = new V1ServiceSpec { ExternalTrafficPolicy = "Cluster" } };
		var node = new V1Node
		{
			Metadata = new V1ObjectMeta { Name = "n" },
			Status = new V1NodeStatus
			{
				Conditions = [new V1NodeCondition { Type = "Ready", Status = "True" }],
			},
		};

		var result = selector.SelectEligibleNodes(service, new[] { node }, Array.Empty<V1EndpointSlice>());
		Assert.Single(result);
	}
}
