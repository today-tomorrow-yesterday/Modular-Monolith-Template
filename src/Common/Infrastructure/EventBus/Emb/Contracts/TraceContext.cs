using System.Diagnostics;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;

public class TraceContext
{
    public string TraceId { get; set; }
    public string ParentSpanId { get; set; }

    public TraceContext()
    {
        var activity = Activity.Current;

        if (activity != null)
        {
            TraceId = activity.TraceId.ToString();
            ParentSpanId = activity.ParentSpanId.ToString();
        }
        else
        {
            TraceId = string.Empty;
            ParentSpanId = string.Empty;
        }
    }

    public bool IsEmpty() => string.IsNullOrEmpty(TraceId) && string.IsNullOrEmpty(ParentSpanId);
}
