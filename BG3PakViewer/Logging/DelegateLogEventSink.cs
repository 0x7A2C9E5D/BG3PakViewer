using Serilog.Core;
using Serilog.Events;

namespace BG3PakViewer.Logging;

/// <summary>
///     Forwards Serilog events to a callback, replacing the deprecated Serilog.Sinks.Observable package.
/// </summary>
internal sealed class DelegateLogEventSink(Action<LogEvent> logEventAdded) : ILogEventSink
{
    public void Emit(LogEvent logEvent)
    {
        logEventAdded(logEvent);
    }
}
