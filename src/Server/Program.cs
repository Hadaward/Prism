using NLog;
using Prism.Core.Service;
using Prism.Core.Service.Testing;
using Prism.Logger;
using Prism.Runtime.Interop;
using Prism.Runtime.Modules;
using Prism.Runtime.Native;
using Prism.Server.Modules;
using ILogger = Prism.Logger.ILogger;

namespace Prism.Server;

/// <summary>
/// Provides the Prism server entry point and bootstraps module loading.
/// </summary>
public static class Program
{
    private static ILogger _log = null!;

    /// <summary>
    /// Starts the Prism server, loads modules, and waits until cancellation is requested.
    /// </summary>
    /// <param name="args">Command-line arguments. They are currently reserved for future use.</param>
    /// <returns><c>0</c> for a graceful shutdown; otherwise <c>1</c> when startup or module execution fails.</returns>
    public static async Task<int> Main(string[] args)
    {
        LoggerFactory.Configure(LogLevel.Info);
        _log = LoggerFactory.GetLogger(nameof(Program));

        var shutdownRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void cancelHandler(object? _, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
            _log.Info("Shutdown requested via Ctrl+C.");
            shutdownRequested.TrySetResult();
        }

        Console.CancelKeyPress += cancelHandler;

        var appDirectory = AppContext.BaseDirectory;
        var modsDirectory = Path.Combine(appDirectory, "mods");
        Directory.CreateDirectory(modsDirectory);

        _log.Info("Prism Server");
        _log.Info($"Application: {appDirectory}");
        _log.Info($"Mods:        {modsDirectory}");

        var services = new ServiceRegistry();
        var testingService = new TestingService();

        services.Provide<ITestingService>(testingService);
        PrismNativeHostAbi.RegisterService(
            Prism_Core_Service_Testing_ITestingServiceNativeAbi.TypeId,
            Prism_Core_Service_Testing_TestingServiceNativeAbi.CreateObject(testingService));

        var internalProvider = new InternalModuleProvider()
            .Register(() => new PrismServerInternalModule());

        using var nativeProvider = new NativeModuleProvider();
        using var loader = new PrismModuleLoader(services)
            .AddProvider(internalProvider)
            .AddProvider(nativeProvider);

        try
        {
            var modules = loader.Discover(appDirectory);
            if (modules.Count == 0)
            {
                _log.Warn("No modules were discovered.");
            }
            else
            {
                _log.Info("Discovered modules:");
                foreach (var module in modules)
                {
                    _log.Info($"- {module.Manifest.Id} {module.Manifest.Version} [{module.Origin}] from {module.Source}");
                }
            }

            _log.Info("Setting up modules...");
            loader.SetupAll();

            _log.Info("Starting modules...");
            loader.StartAll();

            _log.Info("Server running. Press Ctrl+C to shutdown.");
            await shutdownRequested.Task;

            return 0;
        }
        catch (OperationCanceledException)
        {
            return 0;
        }
        catch (Exception ex)
        {
            _log.Fatal(ex, "Server failed.");
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;

            _log.Info("Shutting down modules...");
            loader.ShutdownAll();
            _log.Info("Shutdown complete.");

            LoggerFactory.Shutdown();
        }
    }
}
