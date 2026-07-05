using Prism.Core.Module;
using Prism.Runtime.Interop;

namespace Prism.Runtime.Native;

/// <summary>
/// Adapts a native plugin module ABI record to the managed <see cref="IModule"/> contract.
/// </summary>
internal sealed unsafe class NativeExternalModule : IModule, IDisposable
{
    private readonly PrismNativeModuleAbi* _abi;
    private nint _instance;

    /// <summary>
    /// Creates a managed wrapper for a native module ABI record.
    /// </summary>
    /// <param name="abi">Pointer to the native module ABI entry exported by the plugin.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="abi"/> is <c>null</c>.</exception>
    public NativeExternalModule(PrismNativeModuleAbi* abi)
    {
        if (abi == null)
        {
            throw new ArgumentNullException(nameof(abi));
        }

        _abi = abi;
        Manifest = new ModuleManifest
        {
            Name = abi->Name.ToManagedString(),
            Group = string.IsNullOrWhiteSpace(abi->Group.ToManagedString()) ? "External" : abi->Group.ToManagedString(),
            Version = Version.TryParse(abi->Version.ToManagedString(), out var version) ? version : new Version(1, 0, 0),
        };
    }

    /// <inheritdoc />
    public ModuleManifest Manifest { get; }

    /// <inheritdoc />
    public void Setup(IModuleContext context)
    {
        EnsureCreated();
        var moduleId = PrismNativeAbi.StringToNative(context.ModuleId);
        try
        {
            var status = _abi->Setup(_instance, PrismNativeHostAbi.Get(), moduleId);
            ThrowIfError(status, "setup");
        }
        finally
        {
            moduleId.FreeNative();
        }
    }

    /// <inheritdoc />
    public void Start()
    {
        EnsureCreated();
        ThrowIfError(_abi->Start(_instance), "start");
    }

    /// <inheritdoc />
    public void Shutdown()
    {
        if (_instance == 0)
        {
            return;
        }

        ThrowIfError(_abi->Shutdown(_instance), "shutdown");
    }

    /// <summary>
    /// Destroys the native module instance if it has been created.
    /// </summary>
    public void Dispose()
    {
        if (_instance != 0)
        {
            _abi->Destroy(_instance);
            _instance = 0;
        }
    }

    /// <summary>
    /// Ensures the native module instance exists.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the plugin returns a null module instance.</exception>
    private void EnsureCreated()
    {
        if (_instance == 0)
        {
            _instance = _abi->Create();
            if (_instance == 0)
            {
                throw new InvalidOperationException($"Native module '{Manifest.Id}' returned a null instance.");
            }
        }
    }

    /// <summary>
    /// Converts a native ABI status code into a managed exception when it represents failure.
    /// </summary>
    /// <param name="status">The status code returned by the plugin.</param>
    /// <param name="operation">The operation being executed.</param>
    /// <exception cref="InvalidOperationException">Thrown when <paramref name="status"/> is non-zero.</exception>
    private void ThrowIfError(int status, string operation)
    {
        if (status != 0)
        {
            throw new InvalidOperationException($"Native module '{Manifest.Id}' failed during {operation}. Status: {status}.");
        }
    }
}
