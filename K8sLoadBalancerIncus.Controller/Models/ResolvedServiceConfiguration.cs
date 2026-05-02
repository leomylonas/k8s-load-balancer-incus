namespace K8sLoadBalancerIncus.Controller.Models;

/// <summary>
/// Effective configuration for one service after applying defaults and annotation overrides.
/// </summary>
public sealed class ResolvedServiceConfiguration
{
	/// <summary>
	/// Gets or sets target Incus project.
	/// </summary>
	public string Project { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets target OVN network.
	/// </summary>
	public string Network { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets delete policy (`delete` or `retain`).
	/// </summary>
	public string DeletePolicy { get; set; } = "delete";
}
