using System.Diagnostics;
using System.Text;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;

namespace Bookings.Observability;

public static class TracePropagation
{
    private static readonly TraceContextPropagator Propagator = new();

    public static ActivityContext Parse(string? traceParent, string? traceState) =>
        ActivityContext.TryParse(traceParent, traceState, isRemote: true, out var context) ? context : default;

    public static Dictionary<string, object?> Inject(ActivityContext context)
    {
        var headers = new Dictionary<string, object?>();
        Propagator.Inject(new PropagationContext(context, default), headers,
            static (carrier, name, value) => carrier[name] = value);
        return headers;
    }

    public static ActivityContext Extract(IDictionary<string, object?>? headers)
    {
        if (headers is null) return default;
        return Propagator.Extract(default, headers, static (carrier, name) =>
        {
            if (!carrier.TryGetValue(name, out var value)) return [];
            return value switch
            {
                byte[] bytes => [Encoding.UTF8.GetString(bytes)],
                string text => [text],
                _ => []
            };
        }).ActivityContext;
    }
}
