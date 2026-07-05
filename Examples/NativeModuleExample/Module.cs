using NativeModuleExample.Service;
using Prism.Core.Module;
using Prism.Core.Service.Testing;

namespace NativeModuleExample;

/// <summary>
/// Demonstrates an external NativeAOT Prism module using the same BaseModule API as internal modules.
/// </summary>
public sealed class MyModule : BaseModule
{
    /// <inheritdoc />
    public override ModuleManifest Manifest => new()
    {
        Name = "NativeModuleExample",
        Group = "Example",
        Version = new Version(1, 0, 0),
    };

    /// <summary>
    /// Registers a plugin-provided service through the Prism ABI service bridge.
    /// </summary>
    protected override void OnSetup()
    {
        Context.Log.Info($"OnSetup, Context.ModuleId = {Context.ModuleId}");

        Context.Services.Provide<INativeGreetingService>(new NativeGreetingService());
        Context.Log.Info("Provided INativeGreetingService through the Prism ABI service bridge.");
    }

    /// <summary>
    /// Demonstrates resolving both plugin-provided and host-provided services through the ABI bridge.
    /// </summary>
    protected override void OnStart()
    {
        Context.Log.Info("OnStart");

        var service = Context.Services.Resolve<INativeGreetingService>();
        Context.Log.Info($"Resolved plugin service through ABI: {service?.SayHello("Prism Server") ?? "<missing>"}");

        var prismService = Context.Services.Resolve<ITestingService>();
        if (prismService is null)
        {
            Context.Log.Warn("Prism testing service was not available.");
        }
        else
        {
            Context.Log.Info($"Resolved Prism service through ABI: {prismService.SayHello("NativeModuleExample.dll")}");
        }
    }

    /// <summary>
    /// Logs module shutdown through the Prism logger exposed by the context.
    /// </summary>
    protected override void OnShutdown()
    {
        Context.Log.Info("OnShutdown");
    }
}
