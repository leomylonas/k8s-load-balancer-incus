using K8sLoadBalancerIncus.Controller.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace K8sLoadBalancerIncus.Controller;

/// <summary>
/// Validates Incus API connectivity during application startup and fails fast when unreachable.
/// </summary>
internal sealed class IncusConnectivityStartupCheckService : IHostedService
{
	private readonly ILogger<IncusConnectivityStartupCheckService> _logger;
	private readonly IIncusLoadBalancerClientFactory _incusClientFactory;

	/// <summary>
	/// Creates a startup connectivity checker service.
	/// </summary>
	/// <param name="logger">Logger instance for startup connectivity diagnostics.</param>
	/// <param name="incusClientFactory">Factory used to create Incus clients.</param>
	public IncusConnectivityStartupCheckService(
		ILogger<IncusConnectivityStartupCheckService> logger,
		IIncusLoadBalancerClientFactory incusClientFactory)
	{
		_logger = logger;
		_incusClientFactory = incusClientFactory;
	}

	/// <summary>
	/// Executes the startup connectivity probe and throws on failure.
	/// </summary>
	/// <param name="cancellationToken">A token used to cancel startup processing.</param>
	/// <returns>A task representing the asynchronous startup probe operation.</returns>
	public async Task StartAsync(CancellationToken cancellationToken)
	{
		_logger.LogInformation("Running startup Incus connectivity probe");
		var incusClient = _incusClientFactory.CreateClient();
		await incusClient.CheckConnectionAsync(cancellationToken);
		_logger.LogInformation("Startup Incus connectivity probe completed successfully");
	}

	/// <summary>
	/// Stops the startup connectivity checker service.
	/// </summary>
	/// <param name="cancellationToken">A token used to cancel shutdown processing.</param>
	/// <returns>A completed task.</returns>
	public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
