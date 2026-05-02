using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Constants;
using K8sLoadBalancerIncus.Controller.Services;
using k8s.Models;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Tests;

/// <summary>
/// Unit tests for service ownership policy behavior.
/// </summary>
public sealed class ServiceOwnershipPolicyTests
{
	/// <summary>
	/// Verifies that all-mode claims every LoadBalancer service.
	/// </summary>
	/// <returns>A completed task once assertions have run.</returns>
	[Fact]
	public void ShouldManage_ReturnsTrue_ForAllModeLoadBalancerService()
	{
		var options = Options.Create(new ControllerOptions { ServiceClaimMode = ServiceClaimMode.All, LoadBalancerClass = "demo" });
		var policy = new ServiceOwnershipPolicy(options);

		var service = CreateService(type: "LoadBalancer", loadBalancerClass: null);

		Assert.True(policy.ShouldManage(service));
	}

	/// <summary>
	/// Verifies that class-only mode requires exact class match.
	/// </summary>
	/// <returns>A completed task once assertions have run.</returns>
	[Fact]
	public void ShouldManage_ReturnsFalse_ForClassMismatch()
	{
		var options = Options.Create(new ControllerOptions { ServiceClaimMode = ServiceClaimMode.ClassOnly, LoadBalancerClass = "incus.class" });
		var policy = new ServiceOwnershipPolicy(options);

		var service = CreateService(type: "LoadBalancer", loadBalancerClass: "other.class");

		Assert.False(policy.ShouldManage(service));
	}

	/// <summary>
	/// Creates a service fixture with configurable type and load balancer class.
	/// </summary>
	/// <param name="type">Kubernetes Service type.</param>
	/// <param name="loadBalancerClass">Optional load balancer class value.</param>
	/// <returns>A configured <see cref="V1Service"/> instance.</returns>
	private static V1Service CreateService(string type, string? loadBalancerClass)
	{
		return new V1Service
		{
			Metadata = new V1ObjectMeta
			{
				Name = "svc",
				NamespaceProperty = "default",
				Uid = Guid.NewGuid().ToString("N"),
			},
			Spec = new V1ServiceSpec
			{
				Type = type,
				LoadBalancerClass = loadBalancerClass,
			},
		};
	}
}

/// <summary>
/// Unit tests for annotation precedence rules.
/// </summary>
public sealed class ServiceAnnotationParserTests
{
	/// <summary>
	/// Verifies that service annotations override defaults.
	/// </summary>
	/// <returns>A completed task once assertions have run.</returns>
	[Fact]
	public void Resolve_UsesAnnotationsOverDefaults()
	{
		var options = Options.Create(new ControllerOptions
		{
			Incus = new IncusOptions { DefaultProject = "base-project", DefaultNetwork = "base-network" },
		});

		var parser = new ServiceAnnotationParser(options);

		var service = new V1Service
		{
			Metadata = new V1ObjectMeta
			{
				Name = "svc",
				NamespaceProperty = "default",
				Annotations = new Dictionary<string, string>
				{
					[AnnotationKeys.Project] = "annotated-project",
					[AnnotationKeys.DeletePolicy] = "retain",
				},
			},
			Spec = new V1ServiceSpec { Type = "LoadBalancer" },
		};

		var resolved = parser.Resolve(service, new Dictionary<string, string>
		{
			[DefaultsKeys.Project] = "defaults-project",
			[DefaultsKeys.Network] = "defaults-network",
			[DefaultsKeys.DeletePolicy] = PolicyValues.Delete,
		});

		Assert.Equal("annotated-project", resolved.Project);
		Assert.Equal("defaults-network", resolved.Network);
		Assert.Equal("retain", resolved.DeletePolicy);
	}
}

/// <summary>
/// Unit tests for backend node selection behavior.
/// </summary>
public sealed class BackendNodeSelectorTests
{
	/// <summary>
	/// Verifies local traffic policy keeps only nodes with local ready endpoints.
	/// </summary>
	/// <returns>A completed task once assertions have run.</returns>
	[Fact]
	public void SelectEligibleNodes_LocalPolicyFiltersByEndpointNode()
	{
		var selector = new BackendNodeSelector();

		var service = new V1Service
		{
			Spec = new V1ServiceSpec { ExternalTrafficPolicy = "Local" },
		};

		var readyNodeA = CreateReadyNode("node-a");
		var readyNodeB = CreateReadyNode("node-b");

		var slice = new V1EndpointSlice
		{
			Endpoints = new List<V1Endpoint>
			{
				new()
				{
					NodeName = "node-a",
					Conditions = new V1EndpointConditions
					{
						Ready = true,
					},
				},
			},
		};

		var selected = selector.SelectEligibleNodes(service, new[] { readyNodeA, readyNodeB }, new[] { slice });

		Assert.Single(selected);
		Assert.Equal("node-a", selected.Single().Metadata?.Name);
	}

	/// <summary>
	/// Creates a ready node fixture by name.
	/// </summary>
	/// <param name="name">Node name.</param>
	/// <returns>A node object with Ready=True condition.</returns>
	private static V1Node CreateReadyNode(string name)
	{
		return new V1Node
		{
			Metadata = new V1ObjectMeta
			{
				Name = name,
			},
			Status = new V1NodeStatus
			{
				Conditions =
				[
					new V1NodeCondition
					{
						Type = "Ready",
						Status = "True",
					},
				],
			},
		};
	}
}
