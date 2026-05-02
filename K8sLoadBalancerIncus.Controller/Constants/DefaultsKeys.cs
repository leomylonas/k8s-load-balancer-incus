namespace K8sLoadBalancerIncus.Controller.Constants;

/// <summary>
/// Keys used in the controller defaults ConfigMap.
/// </summary>
public static class DefaultsKeys
{
	/// <summary>
	/// Default Incus project key.
	/// </summary>
	public const string Project = "project";

	/// <summary>
	/// Default Incus network key.
	/// </summary>
	public const string Network = "network";

	/// <summary>
	/// Default delete policy key.
	/// </summary>
	public const string DeletePolicy = "deletePolicy";
}
