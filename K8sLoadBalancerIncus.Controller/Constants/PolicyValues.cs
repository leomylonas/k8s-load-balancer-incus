namespace K8sLoadBalancerIncus.Controller.Constants;

/// <summary>
/// Shared policy literal values.
/// </summary>
public static class PolicyValues
{
	/// <summary>
	/// Delete managed Incus resources during Service deletion.
	/// </summary>
	public const string Delete = "delete";

	/// <summary>
	/// Retain managed Incus resources during Service deletion.
	/// </summary>
	public const string Retain = "retain";
}
