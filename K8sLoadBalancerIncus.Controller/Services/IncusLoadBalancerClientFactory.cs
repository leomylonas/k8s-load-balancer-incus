using K8sLoadBalancerIncus.Controller.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// Produces Incus API clients using configured certificates.
/// </summary>
public sealed class IncusLoadBalancerClientFactory : IIncusLoadBalancerClientFactory
{
	private readonly ControllerOptions _options;
	private readonly ILoggerFactory _loggerFactory;

	/// <summary>
	/// Creates a factory for Incus clients.
	/// </summary>
	/// <param name="options">Bound controller options.</param>
	/// <param name="loggerFactory">Logger factory used to create client loggers.</param>
	public IncusLoadBalancerClientFactory(IOptions<ControllerOptions> options, ILoggerFactory loggerFactory)
	{
		_options = options.Value;
		_loggerFactory = loggerFactory;
	}

	/// <summary>
	/// Creates a configured Incus load balancer client.
	/// </summary>
	/// <returns>A configured Incus load balancer client instance.</returns>
	public IIncusLoadBalancerClient CreateClient()
	{
		return new IncusLoadBalancerClient(_options, _loggerFactory.CreateLogger<IncusLoadBalancerClient>());
	}
}
