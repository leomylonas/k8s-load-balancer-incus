using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Reconciliation;
using K8sLoadBalancerIncus.Controller.Services;
using KubeOps.Abstractions.Builder;
using KubeOps.Operator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace K8sLoadBalancerIncus.Controller;

/// <summary>
/// Program entrypoint for the Kubernetes-to-Incus load balancer controller.
/// </summary>
internal static class Program
{
	/// <summary>
	/// Starts the controller host and registers all required dependencies.
	/// </summary>
	/// <param name="args">Process arguments.</param>
	/// <returns>A task that completes when the host shuts down.</returns>
	private static async Task Main(string[] args)
	{
		// Create the default host builder with environment and command-line support.
		var builder = Host.CreateApplicationBuilder(args);

		// Use Serilog as the sole logging provider and source its behavior from Serilog configuration keys.
		// Keep the async console sink always enabled to avoid synchronous console I/O on reconcile paths.
		builder.Services.AddSerilog(
			(_, loggerConfiguration) => loggerConfiguration
				.ReadFrom.Configuration(builder.Configuration)
				.Enrich.FromLogContext()
				.Enrich.With(new ClassNameEnricher())
				.WriteTo.Async(
					configure => configure.Console(
						outputTemplate: "[{Level:u3} {Timestamp:HH:mm:ss.fff} {ClassName}] {Message:lj}{NewLine}{Exception}")));

		// Register KubeOps operator primitives so leader election and operator style wiring are available.
		builder.Services
			.AddKubernetesOperator(options =>
			{
				// Keep operator diagnostics metadata stable for events/logging.
				options.Name = "k8s-load-balancer-incus";
				options.LeaderElectionType = LeaderElectionType.Single;
			});

		// Bind strongly typed options from environment variables.
		builder.Services
			.AddOptions<ControllerOptions>()
			.BindConfiguration(ControllerOptions.SectionName)
			.ValidateDataAnnotations()
			.ValidateOnStart();

		// Register controller services and reconciliation pipeline.
		builder.Services.AddSingleton<IServiceOwnershipPolicy, ServiceOwnershipPolicy>();
		builder.Services.AddSingleton<IServiceAnnotationParser, ServiceAnnotationParser>();
		builder.Services.AddSingleton<IBackendNodeSelector, BackendNodeSelector>();
		builder.Services.AddSingleton<IIncusLoadBalancerClientFactory, IncusLoadBalancerClientFactory>();
		builder.Services.AddSingleton<IConfigMapDefaultsProvider, ConfigMapDefaultsProvider>();
		builder.Services.AddSingleton<IIncusLoadBalancerReconciler, IncusLoadBalancerReconciler>();
		builder.Services.AddHostedService<IncusConnectivityStartupCheckService>();
		builder.Services.AddHostedService<KubernetesReconcileWorker>();

		// Emit startup configuration summary once the app starts.
		builder.Services.AddHostedService<StartupDiagnosticsService>();

		var app = builder.Build();
		await app.RunAsync();
	}
}
