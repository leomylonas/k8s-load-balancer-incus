using Serilog.Core;
using Serilog.Events;

namespace K8sLoadBalancerIncus.Controller;

/// <summary>
/// Enriches log events with a short class name derived from the full SourceContext value.
/// </summary>
internal sealed class ClassNameEnricher : ILogEventEnricher
{
	/// <summary>
	/// Adds the <c>ClassName</c> property from <c>SourceContext</c> when available.
	/// </summary>
	/// <param name="logEvent">The log event to enrich.</param>
	/// <param name="propertyFactory">Factory used to create structured properties.</param>
	/// <returns>Void.</returns>
	public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
	{
		if (!logEvent.Properties.TryGetValue("SourceContext", out var sourceContextValue))
		{
			return;
		}

		if (sourceContextValue is not ScalarValue scalarValue || scalarValue.Value is not string sourceContext || string.IsNullOrWhiteSpace(sourceContext))
		{
			return;
		}

		// Keep only the right-most segment so logs show class names without namespace noise.
		var lastDotIndex = sourceContext.LastIndexOf('.');
		var className = lastDotIndex >= 0 && lastDotIndex < sourceContext.Length - 1
			? sourceContext[(lastDotIndex + 1)..]
			: sourceContext;

		logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("ClassName", className));
	}
}
