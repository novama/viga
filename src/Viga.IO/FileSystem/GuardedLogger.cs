using Microsoft.Extensions.Logging;

namespace Viga.IO.FileSystem;

// Wraps a logger so that a failing logging provider cannot skip a handler, stop the event queue or end the process
// from a system thread. Logging is a side effect of the watcher; it must never change what the watcher does.
internal sealed class GuardedLogger(ILogger inner) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        try
        {
            return inner.BeginScope(state);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        try
        {
            return inner.IsEnabled(logLevel);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        try
        {
            inner.Log(logLevel, eventId, state, exception, formatter);
        }
        catch (Exception)
        {
            // Swallowed on purpose; see the class comment.
        }
    }
}
