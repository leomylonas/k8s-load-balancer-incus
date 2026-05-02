namespace K8sLoadBalancerIncus.Controller.Constants;

/// <summary>
/// Annotation keys used by managed LoadBalancer services.
/// </summary>
public static class AnnotationKeys
{
	private const string Prefix = "incus.ovn";

	/// <summary>
	/// Optional project override.
	/// </summary>
	public const string Project = Prefix + "/project";

	/// <summary>
	/// Optional network override.
	/// </summary>
	public const string Network = Prefix + "/network";

	/// <summary>
	/// Optional cleanup policy override (`delete` or `retain`).
	/// </summary>
	public const string DeletePolicy = Prefix + "/delete-policy";
}
