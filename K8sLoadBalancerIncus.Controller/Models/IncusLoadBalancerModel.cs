namespace K8sLoadBalancerIncus.Controller.Models;

/// <summary>
/// Desired state for an Incus OVN load balancer.
/// </summary>
public sealed class IncusLoadBalancerModel
{
	/// <summary>
	/// Gets or sets deterministic resource name.
	/// </summary>
	public string Name { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets target project.
	/// </summary>
	public string Project { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets target network.
	/// </summary>
	public string Network { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets frontend VIP when known.
	/// </summary>
	public string? Vip { get; set; }

	/// <summary>
	/// Gets or sets listener definitions (one per protocol/port).
	/// </summary>
	public List<IncusListenerModel> Listeners { get; set; } = new();
}

/// <summary>
/// Listener and backend tuple.
/// </summary>
public sealed class IncusListenerModel
{
	/// <summary>
	/// Gets or sets protocol (`tcp` or `udp`).
	/// </summary>
	public string Protocol { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets frontend port.
	/// </summary>
	public int Port { get; set; }

	/// <summary>
	/// Gets or sets backend targets (`ip:port`).
	/// </summary>
	public List<string> Backends { get; set; } = new();
}
