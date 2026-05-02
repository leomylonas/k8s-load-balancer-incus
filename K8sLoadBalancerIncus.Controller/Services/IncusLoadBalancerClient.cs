using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;
using K8sLoadBalancerIncus.Controller.Configuration;
using K8sLoadBalancerIncus.Controller.Models;
using Microsoft.Extensions.Logging;

namespace K8sLoadBalancerIncus.Controller.Services;

/// <summary>
/// HTTP-based Incus client for OVN load balancer resources.
/// </summary>
public sealed class IncusLoadBalancerClient : IIncusLoadBalancerClient
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

	private readonly ILogger<IncusLoadBalancerClient> _logger;
	private readonly HttpClient _httpClient;

	/// <summary>
	/// Creates the client and configures mTLS transport.
	/// </summary>
	/// <param name="options">Bound controller options.</param>
	/// <param name="logger">Logger instance.</param>
	public IncusLoadBalancerClient(ControllerOptions options, ILogger<IncusLoadBalancerClient> logger)
	{
		_logger = logger;

		// Load certificates from mounted secret material.
		var caCertificatePath = options.Incus.CaCertificatePath;
		var pinnedServerCertificatePath = options.Incus.ServerCertificatePath;
		var clientCertPem = File.ReadAllText(options.Incus.ClientCertificatePath);
		var clientKeyPem = File.ReadAllText(options.Incus.ClientKeyPath);
		var ignoreServerCertificateErrors = options.Incus.IgnoreServerCertificateErrors;
		_logger.LogInformation(
			"Initializing Incus client for endpoint {Endpoint} (ignore cert errors: {IgnoreCertErrors}, server cert path configured: {HasPinnedCert}, ca cert path configured: {HasCaCert})",
			options.Incus.ApiEndpoint,
			ignoreServerCertificateErrors,
			!string.IsNullOrWhiteSpace(pinnedServerCertificatePath),
			!string.IsNullOrWhiteSpace(caCertificatePath));

		var handler = new HttpClientHandler();

		// Attach client identity cert used for Incus trust auth.
		var clientCert = X509Certificate2.CreateFromPem(clientCertPem, clientKeyPem);
		handler.ClientCertificates.Add(clientCert);

		// Validate server certificate according to configured verification mode.
		handler.ServerCertificateCustomValidationCallback = (_, cert, _, _) =>
		{
			// Explicit insecure mode is useful for local development and test environments.
			if (ignoreServerCertificateErrors)
			{
				_logger.LogWarning("Incus TLS certificate validation is disabled by configuration");
				return true;
			}

			if (cert is null)
			{
				return false;
			}

			// If an explicit server certificate file is provided, pin server identity to that cert.
			if (!string.IsNullOrWhiteSpace(pinnedServerCertificatePath) && File.Exists(pinnedServerCertificatePath))
			{
				_logger.LogDebug("Using pinned server certificate from {ServerCertificatePath}", pinnedServerCertificatePath);
				var pinnedServerCert = X509Certificate2.CreateFromPemFile(pinnedServerCertificatePath);
				var currentServerCert = new X509Certificate2(cert);
				return string.Equals(
					pinnedServerCert.Thumbprint,
					currentServerCert.Thumbprint,
					StringComparison.OrdinalIgnoreCase);
			}

			// Fallback: validate server cert chain against configured CA bundle.
			if (string.IsNullOrWhiteSpace(caCertificatePath) || !File.Exists(caCertificatePath))
			{
				_logger.LogError("Incus TLS validation failed because no valid CA certificate path is available");
				return false;
			}
			_logger.LogDebug("Using CA-based server certificate validation from {CaCertificatePath}", caCertificatePath);

			var caPem = File.ReadAllText(caCertificatePath);
			using var customChain = new X509Chain();
			customChain.ChainPolicy.ExtraStore.Add(X509Certificate2.CreateFromPem(caPem));
			customChain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority;
			customChain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;

			return customChain.Build(new X509Certificate2(cert));
		};

		_httpClient = new HttpClient(handler)
		{
			BaseAddress = new Uri(options.Incus.ApiEndpoint.TrimEnd('/') + "/"),
		};
		_logger.LogDebug("Incus HTTP client initialized with base address {BaseAddress}", _httpClient.BaseAddress);
	}

	/// <summary>
	/// Creates the client with an externally provided HTTP transport (used by tests).
	/// </summary>
	/// <param name="httpClient">HTTP client used for Incus API calls.</param>
	/// <param name="logger">Logger instance.</param>
	internal IncusLoadBalancerClient(HttpClient httpClient, ILogger<IncusLoadBalancerClient> logger)
	{
		_httpClient = httpClient;
		_logger = logger;
	}

	/// <summary>
	/// Verifies Incus API connectivity by calling the root API endpoint.
	/// </summary>
	/// <param name="cancellationToken">A token used to cancel the request.</param>
	/// <returns>A task representing the asynchronous health-check operation.</returns>
	public async Task CheckConnectionAsync(CancellationToken cancellationToken)
	{
		_logger.LogInformation("Checking Incus API connectivity at {BaseAddress}", _httpClient.BaseAddress);
		var response = await _httpClient.GetAsync("1.0", cancellationToken);
		await EnsureSuccessWithBodyAsync(response, "Incus connectivity check failed", cancellationToken);
		_logger.LogInformation("Incus API connectivity check succeeded");
	}

	/// <summary>
	/// Creates or updates an Incus OVN load balancer and returns the assigned VIP.
	/// </summary>
	/// <param name="model">Desired load balancer model.</param>
	/// <param name="cancellationToken">A token used to cancel the request.</param>
	/// <returns>The Incus-assigned listen address for the load balancer.</returns>
	public async Task<string> UpsertLoadBalancerAsync(IncusLoadBalancerModel model, CancellationToken cancellationToken)
	{
		_logger.LogDebug(
			"Upserting Incus LB {Name} in {Project}/{Network} with {ListenerCount} listeners",
			model.Name,
			model.Project,
			model.Network,
			model.Listeners.Count);
		var existing = await FindByServiceNameAsync(model.Project, model.Network, model.Name, cancellationToken);
		var payload = BuildPutPayload(model);

		if (existing is null)
		{
			// Ask Incus to allocate the listen address by omitting listen_address in POST payload.
			var createPayload = new IncusNetworkLoadBalancersPost
			{
				Description = payload.Description,
				Config = payload.Config,
				Backends = payload.Backends,
				Ports = payload.Ports,
			};

			var createUri = BuildLoadBalancersCollectionUri(model.Project, model.Network);
			_logger.LogInformation("Creating Incus LB {Name} in {Project}/{Network}", model.Name, model.Project, model.Network);
			var createResponse = await _httpClient.PostAsJsonAsync(createUri, createPayload, JsonOptions, cancellationToken);
			await EnsureSuccessWithBodyAsync(createResponse, $"Incus create LB failed for {model.Name}", cancellationToken);

			var created = await FindByServiceNameAsync(model.Project, model.Network, model.Name, cancellationToken);
			if (created is null || string.IsNullOrWhiteSpace(created.ListenAddress))
			{
				throw new InvalidOperationException($"Incus did not return an allocated listen address for service '{model.Name}'.");
			}

			_logger.LogInformation("Created Incus LB {Name} with allocated VIP {Vip}", model.Name, created.ListenAddress);
			return created.ListenAddress;
		}

		var updateUri = BuildLoadBalancerUri(model.Project, model.Network, existing.ListenAddress);
		_logger.LogInformation("Updating Incus LB {Name} at VIP {Vip}", model.Name, existing.ListenAddress);
		var updateResponse = await _httpClient.PutAsJsonAsync(updateUri, payload, JsonOptions, cancellationToken);
		await EnsureSuccessWithBodyAsync(updateResponse, $"Incus update LB failed for {model.Name}", cancellationToken);

		_logger.LogDebug("Updated Incus LB {Name} and kept existing VIP {Vip}", model.Name, existing.ListenAddress);
		return existing.ListenAddress;
	}

	/// <summary>
	/// Deletes the managed Incus load balancer identified by the deterministic service name.
	/// </summary>
	/// <param name="project">Incus project name.</param>
	/// <param name="network">Incus network name.</param>
	/// <param name="name">Deterministic managed service name key.</param>
	/// <param name="cancellationToken">A token used to cancel the request.</param>
	/// <returns>A task representing the asynchronous delete operation.</returns>
	public async Task DeleteLoadBalancerAsync(string project, string network, string name, CancellationToken cancellationToken)
	{
		_logger.LogDebug("Deleting Incus LB for service key {Name} in {Project}/{Network}", name, project, network);
		var match = await FindByServiceNameAsync(project, network, name, cancellationToken);
		if (match is null)
		{
			_logger.LogDebug("No Incus LB found for service key {Name}; delete is a no-op", name);
			return;
		}

		var deleteUri = BuildLoadBalancerUri(project, network, match.ListenAddress);
		var response = await _httpClient.DeleteAsync(deleteUri, cancellationToken);

		// 404 delete is treated as success to keep deletion idempotent.
		if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound)
		{
			_logger.LogInformation("Deleted Incus LB for service key {Name} at VIP {Vip}", name, match.ListenAddress);
			return;
		}

		var body = await response.Content.ReadAsStringAsync(cancellationToken);
		_logger.LogError("Incus delete failed for {Name}: {StatusCode} {Body}", name, response.StatusCode, body);
		response.EnsureSuccessStatusCode();
	}

	private async Task<IncusNetworkLoadBalancer?> FindByServiceNameAsync(
		string project,
		string network,
		string serviceName,
		CancellationToken cancellationToken)
	{
		var loadBalancers = await ListLoadBalancersDetailedAsync(project, network, cancellationToken);
		_logger.LogTrace(
			"Searched {Count} Incus load balancers for service key {ServiceName} in {Project}/{Network}",
			loadBalancers.Count,
			serviceName,
			project,
			network);

		return loadBalancers.FirstOrDefault(lb =>
			lb.Config.TryGetValue("user.k8s.service_name", out var storedName) &&
			string.Equals(storedName, serviceName, StringComparison.Ordinal));
	}

	private async Task<IReadOnlyCollection<IncusNetworkLoadBalancer>> ListLoadBalancersDetailedAsync(
		string project,
		string network,
		CancellationToken cancellationToken)
	{
		var uri = BuildLoadBalancersCollectionUri(project, network) + "&recursion=1";
		var response = await _httpClient.GetAsync(uri, cancellationToken);
		await EnsureSuccessWithBodyAsync(response, "Failed to list Incus load balancers", cancellationToken);

		var wrapper = await response.Content.ReadFromJsonAsync<IncusResponse<List<IncusNetworkLoadBalancer>>>(JsonOptions, cancellationToken);
		var result = wrapper?.Metadata ?? [];
		_logger.LogTrace("Fetched {Count} Incus load balancers from {Project}/{Network}", result.Count, project, network);
		return result;
	}

	private static string BuildLoadBalancersCollectionUri(string project, string network)
	{
		return $"1.0/networks/{Uri.EscapeDataString(network)}/load-balancers?project={Uri.EscapeDataString(project)}";
	}

	private static string BuildLoadBalancerUri(string project, string network, string listenAddress)
	{
		return $"1.0/networks/{Uri.EscapeDataString(network)}/load-balancers/{Uri.EscapeDataString(listenAddress)}?project={Uri.EscapeDataString(project)}";
	}

	private static async Task EnsureSuccessWithBodyAsync(HttpResponseMessage response, string message, CancellationToken cancellationToken)
	{
		if (response.IsSuccessStatusCode)
		{
			return;
		}

		var body = await response.Content.ReadAsStringAsync(cancellationToken);
		throw new HttpRequestException($"{message}: {(int)response.StatusCode} {response.ReasonPhrase}; body={body}");
	}

	private static IncusNetworkLoadBalancerPut BuildPutPayload(IncusLoadBalancerModel model)
	{
		var backends = new List<IncusNetworkLoadBalancerBackend>();
		var ports = new List<IncusNetworkLoadBalancerPort>();
		var backendCounter = 0;

		foreach (var listener in model.Listeners)
		{
			var backendNames = new List<string>();

			foreach (var backend in listener.Backends)
			{
				var parts = backend.Split(':', 2, StringSplitOptions.TrimEntries);
				if (parts.Length != 2)
				{
					continue;
				}

				var backendName = $"b{backendCounter++}";
				backendNames.Add(backendName);

				backends.Add(new IncusNetworkLoadBalancerBackend
				{
					Name = backendName,
					Description = $"backend {parts[0]}:{parts[1]}",
					TargetAddress = parts[0],
					TargetPort = parts[1],
				});
			}

			ports.Add(new IncusNetworkLoadBalancerPort
			{
				Description = $"{listener.Protocol}/{listener.Port}",
				Protocol = listener.Protocol,
				ListenPort = listener.Port.ToString(),
				TargetBackend = backendNames,
			});
		}

		return new IncusNetworkLoadBalancerPut
		{
			Description = $"Managed by k8s-load-balancer-incus: {model.Name}",
			Config = new Dictionary<string, string>
			{
				["user.k8s.service_name"] = model.Name,
			},
			Backends = backends,
			Ports = ports,
		};
	}

	private sealed class IncusResponse<T>
	{
		/// <summary>
		/// Gets or sets the API metadata payload.
		/// </summary>
		[JsonPropertyName("metadata")]
		public T? Metadata { get; set; }
	}

	private sealed class IncusNetworkLoadBalancer
	{
		/// <summary>
		/// Gets or sets listen address.
		/// </summary>
		[JsonPropertyName("listen_address")]
		public string ListenAddress { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets config map.
		/// </summary>
		[JsonPropertyName("config")]
		public Dictionary<string, string> Config { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	}

	private sealed class IncusNetworkLoadBalancersPost : IncusNetworkLoadBalancerPut
	{
		// Intentionally no listen_address field so Incus performs allocation.
	}

	private class IncusNetworkLoadBalancerPut
	{
		/// <summary>
		/// Gets or sets description.
		/// </summary>
		public string Description { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets config keys.
		/// </summary>
		[JsonPropertyName("config")]
		public Dictionary<string, string> Config { get; set; } = new(StringComparer.OrdinalIgnoreCase);

		/// <summary>
		/// Gets or sets backend list.
		/// </summary>
		[JsonPropertyName("backends")]
		public List<IncusNetworkLoadBalancerBackend> Backends { get; set; } = new();

		/// <summary>
		/// Gets or sets ports list.
		/// </summary>
		[JsonPropertyName("ports")]
		public List<IncusNetworkLoadBalancerPort> Ports { get; set; } = new();
	}

	private sealed class IncusNetworkLoadBalancerBackend
	{
		/// <summary>
		/// Gets or sets backend name.
		/// </summary>
		public string Name { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets backend description.
		/// </summary>
		public string Description { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets backend target IP.
		/// </summary>
		[JsonPropertyName("target_address")]
		public string TargetAddress { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets backend target port.
		/// </summary>
		[JsonPropertyName("target_port")]
		public string TargetPort { get; set; } = string.Empty;
	}

	private sealed class IncusNetworkLoadBalancerPort
	{
		/// <summary>
		/// Gets or sets port description.
		/// </summary>
		public string Description { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets protocol.
		/// </summary>
		public string Protocol { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets listen port(s).
		/// </summary>
		[JsonPropertyName("listen_port")]
		public string ListenPort { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets backend names for this listener.
		/// </summary>
		[JsonPropertyName("target_backend")]
		public List<string> TargetBackend { get; set; } = new();
	}
}
