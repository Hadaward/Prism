using NLog;
using NLog.Config;
using NLog.Layouts;

namespace Prism.Logger;

/// <summary>
/// Configures and creates Prism loggers backed by NLog.
/// </summary>
public static class LoggerFactory
{
    private static bool _configured;

    /// <summary>
    /// Configures NLog with Prism's console target if it has not already been configured.
    /// </summary>
    /// <param name="minimumLevel">The minimum log level written to the console.</param>
    public static void Configure(LogLevel minimumLevel)
    {
        if (_configured)
        {
            return;
        }

        _configured = true;

        var config = new LoggingConfiguration();
        var target = new ColoredConsoleTarget
        {
            Name = "console",
            Layout = CreateLayout(),
        };

        config.AddTarget("console", target);
        config.AddRule(minimumLevel, LogLevel.Fatal, "console");

        LogManager.Configuration = config;
    }

    /// <summary>
    /// Creates a Prism logger for the supplied name.
    /// </summary>
    /// <param name="name">The logger name, usually a module id or component name.</param>
    /// <returns>A Prism logger backed by NLog.</returns>
    public static ILogger GetLogger(string name) => new PrismLogger(name);

    /// <summary>
    /// Flushes and shuts down the underlying logging system.
    /// </summary>
    public static void Shutdown() => LogManager.Shutdown();

    /// <summary>
    /// Creates the console log layout used by Prism.
    /// </summary>
    /// <returns>The NLog layout used by the console target.</returns>
    private static Layout CreateLayout() =>
        new SimpleLayout("${date:format=HH\\:mm\\:ss\\.fff} | ${level:uppercase=true:padding=5} | ${logger:shortName=true:padding=24} | ${message}${onexception:|${newline}${exception:format=tostring}}");
}
