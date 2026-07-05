using NLog;
using NLog.Targets;
using Spectre.Console;

namespace Prism.Logger;

/// <summary>
/// NLog target that writes colorized log messages through Spectre.Console.
/// </summary>
internal sealed class ColoredConsoleTarget : TargetWithLayout
{
    /// <summary>
    /// Renders a log event and writes it to the console.
    /// </summary>
    /// <param name="logEvent">The NLog event to write.</param>
    protected override void Write(LogEventInfo logEvent)
    {
        var message = RenderLogEvent(Layout, logEvent);
        var color = GetColorForLevel(logEvent.Level);
        ConsoleRenderer.WriteMarkup($"[{color}]{Markup.Escape(message)}[/]");
    }

    /// <summary>
    /// Maps an NLog level to a Spectre.Console color name.
    /// </summary>
    /// <param name="level">The NLog level to map.</param>
    /// <returns>The Spectre.Console color name.</returns>
    private static string GetColorForLevel(LogLevel level) =>
        level.Name switch
        {
            "Trace" => "darkgray",
            "Debug" => "blue",
            "Info" => "green",
            "Warn" => "yellow",
            "Error" => "red",
            "Fatal" => "red",
            _ => "white",
        };
}
