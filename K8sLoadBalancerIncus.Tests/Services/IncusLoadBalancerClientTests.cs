using System.Net;
using System.Text;
using K8sLoadBalancerIncus.Controller.Models;
using K8sLoadBalancerIncus.Controller.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace K8sLoadBalancerIncus.Tests;

/// <summary>
/// Integration-style HTTP tests for Incus load balancer client behavior.
/// </summary>
public sealed class IncusLoadBalancerClientTests
{
	/// <summary>
	/// Verifies startup connectivity probe succeeds when Incus root endpoint responds successfully.
	/// </summary>
	/// <returns>A task representing asynchronous test execution.</returns>
	[Fact]
	public async Task CheckConnectionAsync_Succeeds_WhenRootEndpointIsHealthy()
	{
		var handler = new FakeHttpMessageHandler(request =>
		{
			if (request.Method == HttpMethod.Get && request.RequestUri is not null && request.RequestUri.ToString().EndsWith("/1.0", StringComparison.Ordinal))
			{
				return new HttpResponseMessage(HttpStatusCode.OK)
				{
					Content = new StringContent("{\"metadata\":{}}", Encoding.UTF8, "application/json"),
				};
			}

			throw new InvalidOperationException("Unexpected HTTP request");
		});

		var client = CreateClient(handler);
		await client.CheckConnectionAsync(CancellationToken.None);
	}

	/// <summary>
	/// Verifies upsert creates a load balancer and returns allocated VIP when missing.
	/// </summary>
	/// <returns>A task representing asynchronous test execution.</returns>
	[Fact]
	public async Task UpsertLoadBalancerAsync_CreatesAndReturnsAllocatedVip_WhenMissing()
	{
		var calls = new List<string>();

		var handler = new FakeHttpMessageHandler((Func<HttpRequestMessage, Task<HttpResponseMessage>>)(request =>
		{
			calls.Add($"{request.Method} {request.RequestUri}");

			if (request.Method == HttpMethod.Get)
			{
				// First GET: no LB exists. Second GET: Incus shows created LB with allocated address.
				var getCount = calls.Count(c => c.StartsWith("GET", StringComparison.Ordinal));
				if (getCount == 1)
				{
					return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
					{
						Content = new StringContent("{\"metadata\":[]}", Encoding.UTF8, "application/json"),
					});
				}

				return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
				{
					Content = new StringContent("{\"metadata\":[{\"listen_address\":\"192.0.2.55\",\"config\":{\"user.k8s.service_name\":\"k8s-svc-uid\"}}]}", Encoding.UTF8, "application/json"),
				});
			}

			if (request.Method == HttpMethod.Post)
			{
				return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
				{
					Content = new StringContent("{\"metadata\":{}}", Encoding.UTF8, "application/json"),
				});
			}

			throw new InvalidOperationException("Unexpected HTTP request");
		}));

		var client = CreateClient(handler);
		var vip = await client.UpsertLoadBalancerAsync(CreateModel(), CancellationToken.None);

		Assert.Equal("192.0.2.55", vip);
		Assert.Contains(calls, c => c.StartsWith("POST", StringComparison.Ordinal));
	}

	/// <summary>
	/// Verifies upsert updates existing load balancer and returns existing VIP.
	/// </summary>
	/// <returns>A task representing asynchronous test execution.</returns>
	[Fact]
	public async Task UpsertLoadBalancerAsync_Updates_WhenExisting()
	{
		var calls = new List<string>();

		var handler = new FakeHttpMessageHandler(async request =>
		{
			calls.Add($"{request.Method} {request.RequestUri}");

			if (request.Method == HttpMethod.Get)
			{
				return new HttpResponseMessage(HttpStatusCode.OK)
				{
					Content = new StringContent("{\"metadata\":[{\"listen_address\":\"192.0.2.10\",\"config\":{\"user.k8s.service_name\":\"k8s-svc-uid\"}}]}", Encoding.UTF8, "application/json"),
				};
			}

			if (request.Method == HttpMethod.Put)
			{
				var payload = await request.Content!.ReadAsStringAsync();
				Assert.Contains("\"ports\"", payload, StringComparison.Ordinal);
				return new HttpResponseMessage(HttpStatusCode.OK)
				{
					Content = new StringContent("{\"metadata\":{}}", Encoding.UTF8, "application/json"),
				};
			}

			throw new InvalidOperationException("Unexpected HTTP request");
		});

		var client = CreateClient(handler);
		var vip = await client.UpsertLoadBalancerAsync(CreateModel(), CancellationToken.None);

		Assert.Equal("192.0.2.10", vip);
		Assert.Equal(2, calls.Count);
		Assert.StartsWith("GET", calls[0], StringComparison.Ordinal);
		Assert.StartsWith("PUT", calls[1], StringComparison.Ordinal);
	}

	/// <summary>
	/// Verifies delete handles missing resources as successful operation.
	/// </summary>
	/// <returns>A task representing asynchronous test execution.</returns>
	[Fact]
	public async Task DeleteLoadBalancerAsync_IgnoresNotFoundDelete()
	{
		var handler = new FakeHttpMessageHandler(request =>
		{
			if (request.Method == HttpMethod.Get)
			{
				var body = "{\"metadata\":[{\"listen_address\":\"192.0.2.10\",\"config\":{\"user.k8s.service_name\":\"k8s-svc-uid\"}}]}";
				return new HttpResponseMessage(HttpStatusCode.OK)
				{
					Content = new StringContent(body, Encoding.UTF8, "application/json"),
				};
			}

			if (request.Method == HttpMethod.Delete)
			{
				return new HttpResponseMessage(HttpStatusCode.NotFound);
			}

			throw new InvalidOperationException("Unexpected HTTP request");
		});

		var client = CreateClient(handler);
		await client.DeleteLoadBalancerAsync("default", "ovn", "k8s-svc-uid", CancellationToken.None);
	}

	/// <summary>
	/// Creates a test Incus client backed by the provided fake HTTP handler.
	/// </summary>
	/// <param name="handler">HTTP handler used to emulate Incus responses.</param>
	/// <returns>A configured Incus client instance for tests.</returns>
	private static IncusLoadBalancerClient CreateClient(HttpMessageHandler handler)
	{
		var httpClient = new HttpClient(handler)
		{
			BaseAddress = new Uri("https://incus.example:8443/"),
		};

		return new IncusLoadBalancerClient(httpClient, NullLogger<IncusLoadBalancerClient>.Instance);
	}

	/// <summary>
	/// Creates a baseline desired model for load balancer upsert tests.
	/// </summary>
	/// <returns>A deterministic load balancer model fixture.</returns>
	private static IncusLoadBalancerModel CreateModel()
	{
		return new IncusLoadBalancerModel
		{
			Name = "k8s-svc-uid",
			Project = "default",
			Network = "ovn",
			Listeners =
			[
				new IncusListenerModel
				{
					Protocol = "tcp",
					Port = 80,
					Backends = ["10.0.0.10:30080", "10.0.0.11:30080"],
				},
			],
		};
	}

	/// <summary>
	/// Small in-memory HTTP handler used to emulate Incus endpoints in tests.
	/// </summary>
	private sealed class FakeHttpMessageHandler : HttpMessageHandler
	{
		private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;

		/// <summary>
		/// Creates a fake handler from an asynchronous callback.
		/// </summary>
		/// <param name="handler">Async callback used to handle requests.</param>
		public FakeHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
		{
			_handler = handler;
		}

		/// <summary>
		/// Creates a fake handler from a synchronous callback.
		/// </summary>
		/// <param name="handler">Sync callback used to handle requests.</param>
		public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
		{
			_handler = request => Task.FromResult(handler(request));
		}

		/// <summary>
		/// Dispatches outgoing HTTP requests to the configured fake handler callback.
		/// </summary>
		/// <param name="request">The outgoing HTTP request.</param>
		/// <param name="cancellationToken">Token used to cancel the request pipeline.</param>
		/// <returns>A task that resolves to the synthetic HTTP response.</returns>
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			return _handler(request);
		}
	}
}
