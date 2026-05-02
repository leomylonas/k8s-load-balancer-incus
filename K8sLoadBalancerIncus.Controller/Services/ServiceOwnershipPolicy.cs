using K8sLoadBalancerIncus.Controller.Configuration;
using k8s.Models;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Implements ownership selection logic using controller options.
/// </summary>
public sealed class ServiceOwnershipPolicy : IServiceOwnershipPolicy
{
	private readonly ControllerOptions _options;

	/// <summary>
	/// Creates ownership policy from controller options.
	/// </summary>
	/// <param name="options">Bound controller options.</param>
	public ServiceOwnershipPolicy(IOptions<ControllerOptions> options)
	{
		_options = options.Value;
	}

	/// <summary>
	/// Determines whether the given Service should be reconciled by this controller.
	/// </summary>
	/// <param name="service">The Kubernetes Service under evaluation.</param>
	/// <returns><see langword="true"/> when the service should be managed; otherwise <see langword="false"/>.</returns>
	public bool ShouldManage(V1Service service)
	{
		// Ignore all non-LoadBalancer services immediately.
		if (!string.Equals(service.Spec?.Type, "LoadBalancer", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		// In all-mode, every LB service is managed.
		if (_options.ServiceClaimMode == ServiceClaimMode.All)
		{
			return true;
		}

		// In class-only mode, class must match exactly.
		return string.Equals(service.Spec?.LoadBalancerClass, _options.LoadBalancerClass, StringComparison.Ordinal);
	}
}
