# Prism
Prism is a small proof of concept that demonstrates how to build a plugin loading system with .NET and NativeAOT. It is not intended to be a production server; it is an example of the approach that can later be applied to other projects.

The project shows how a NativeAOT host can load external plugins published as native libraries, without loading managed assemblies or depending on CoreCLR at runtime. Plugin authors still write normal C# modules by deriving from `BaseModule` and the SDK generator will produce the native ABI glue used by the host and plugin to communicate.

## Project layout
```text
src/Core              Shared module and service contracts
src/Logger            Logging abstractions and console logger
src/Runtime           Module loader, ABI types, and native plugin bridge
src/SDK               MSBuild integration for plugin ABI generation
src/SDK.Generator     Command-line ABI generator used by the SDK targets
src/Server            Example host executable
Examples/NativeModuleExample  Example external NativeAOT plugin
```

## How it works
The example host creates a service registry, registers internal services, and builds a module loader with two module sources:

- `InternalModuleProvider` loads modules compiled directly into the host.
- `NativeModuleProvider` scans the `mods` directory for native plugin libraries: `.dll`, `.so`, or `.dylib`.

A native plugin exports the generated Prism entry point. The host opens the library, reads the plugin ABI, validates the ABI version, creates each exported module, and calls the normal lifecycle:

```text
Setup -> Start -> Shutdown
```

External modules receive an `IModuleContext` backed by the native host ABI, so they can log and provide or resolve services through the same API used by internal modules.

## Build and run
Run commands from the repository root.

Publish the example host as NativeAOT:

```powershell
dotnet publish src\Server\Server.csproj -c Release -r win-x64 -p:PublishAot=true
```

Run the generated executable:

```powershell
src\Server\bin\Release\net10.0\win-x64\native\Prism.Server.exe
```

Publish the example plugin:

```powershell
dotnet publish Examples\NativeModuleExample\NativeModuleExample.csproj -c Release -r win-x64 -p:PublishAot=true
```

The example plugin project is configured to copy its published native library into the host output `mods` directory. After publishing it, run the host again to see both internal and external modules being loaded.

## Creating a plugin
A plugin module derives from `BaseModule` and overrides `Manifest` plus the lifecycle hooks it needs:

```csharp
public sealed class MyModule : BaseModule
{
    public override ModuleManifest Manifest => new()
    {
        Name = "NativeModuleExample",
        Group = "Example",
        Version = new Version(1, 0, 0),
    };

    protected override void OnSetup()
    {
        Context.Log.Info("Module setup.");
    }

    protected override void OnStart()
    {
        Context.Log.Info("Module started.");
    }
}
```

A plugin project should enable NativeAOT and Prism ABI generation:

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
  <SelfContained>true</SelfContained>
  <NativeLib>Shared</NativeLib>
  <RuntimeIdentifier>win-x64</RuntimeIdentifier>
  <PrismGeneratePluginAbi>true</PrismGeneratePluginAbi>
</PropertyGroup>
```
