using Prism.Core.Module;
using Prism.Core.Service.Testing;

namespace Prism.Server.Modules;

/// <summary>
/// Demonstrates a first-party module compiled into the Prism server.
/// </summary>
/// <remarks>
/// This module intentionally uses <see cref="BaseModule"/> so the internal module API mirrors the
/// API used by external NativeAOT modules.
/// </remarks>
internal sealed class PrismServerInternalModule : BaseModule
{
    /// <inheritdoc />
    public override ModuleManifest Manifest => new()
    {
        Name = "ServerBootstrap",
        Group = "Prism",
        Version = new Version(1, 0, 0),
    };

    /// <summary>
    /// Logs setup and validates that the module received its own context.
    /// </summary>
    protected override void OnSetup()
    {
        Log.Info($"Internal module setup with context '{Context.ModuleId}'.");
    }

    /// <summary>
    /// Demonstrates resolving a host-provided service from an internal module.
    /// </summary>
    protected override void OnStart()
    {
        Log.Info("Internal module start.");

        var testingService = Context.Services.Resolve<ITestingService>();
        if (testingService is null)
        {
            Log.Warn("Testing service was not available to the internal module.");
            return;
        }

        Log.Info($"Resolved Prism service from internal module: {testingService.SayHello(Manifest.Id)}");
    }

    /// <summary>
    /// Logs shutdown for the internal demonstration module.
    /// </summary>
    protected override void OnShutdown()
    {
        Log.Info("Internal module shutdown.");
    }
}
