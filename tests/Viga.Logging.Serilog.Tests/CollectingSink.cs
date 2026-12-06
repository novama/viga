using Serilog.Core;
using Serilog.Events;

namespace Viga.Logging.Serilog.Tests;

// Keeps the events it receives, after enrichers and destructuring policies ran, so tests can look at them.
internal sealed class CollectingSink : ILogEventSink
{
    private readonly List<LogEvent> _events = [];

    public IReadOnlyList<LogEvent> Events
    {
        get
        {
            lock (_events)
            {
                return [.. _events];
            }
        }
    }

    public LogEvent Single => Events.ShouldHaveSingleItem();

    public void Emit(LogEvent logEvent)
    {
        lock (_events)
        {
            _events.Add(logEvent);
        }
    }
}
