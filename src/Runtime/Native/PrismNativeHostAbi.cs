using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Prism.Logger;
using Prism.Runtime.Interop;

namespace Prism.Runtime.Native;

/// <summary>
/// Provides the host-side ABI table and service bridge used by external native plugins.
/// </summary>
public static unsafe class PrismNativeHostAbi
{
    private static readonly ConcurrentDictionary<ulong, PrismAbiObject> ServicesByTypeId = new();

    private static PrismHostAbi* s_host;

    /// <summary>
    /// Gets a pointer to the singleton host ABI table.
    /// </summary>
    /// <returns>A stable pointer that remains valid for the process lifetime.</returns>
    public static PrismHostAbi* Get()
    {
        if (s_host == null)
        {
            s_host = (PrismHostAbi*)NativeMemory.Alloc((nuint)sizeof(PrismHostAbi));
            s_host->AbiVersion = PrismNativePluginContracts.AbiVersion;
            s_host->Log = &Log;
            s_host->ProvideService = &ProvideService;
            s_host->ResolveService = &ResolveService;
        }

        return s_host;
    }

    /// <summary>
    /// Registers a host-provided ABI service that can be resolved by external plugins.
    /// </summary>
    /// <param name="typeId">The stable ABI TypeId for the service contract.</param>
    /// <param name="service">The ABI object representing the service instance.</param>
    /// <returns>An ABI call result describing success or validation failure.</returns>
    public static PrismAbiCallResult RegisterService(ulong typeId, PrismAbiObject service)
    {
        if (typeId == 0 || service.Handle == 0)
        {
            return PrismAbiCallResult.Fail(PrismAbiStatus.InvalidArgument, "Invalid service ABI object.");
        }

        ServicesByTypeId[typeId] = service;
        return PrismAbiCallResult.Ok();
    }

    /// <summary>
    /// Receives a log message from a native plugin and forwards it to the Prism logger.
    /// </summary>
    /// <param name="loggerName">The UTF-8 logger name requested by the plugin.</param>
    /// <param name="level">The numeric log level used by the generated plugin ABI.</param>
    /// <param name="message">The UTF-8 log message.</param>
    [UnmanagedCallersOnly]
    private static void Log(PrismAbiString loggerName, int level, PrismAbiString message)
    {
        var name = PrismNativeAbi.StringFromNative(loggerName) ?? "NativePlugin";
        var text = PrismNativeAbi.StringFromNative(message) ?? string.Empty;
        var logger = LoggerFactory.GetLogger(name);

        switch (level)
        {
            case 0: logger.Trace(text); break;
            case 1: logger.Debug(text); break;
            case 2: logger.Info(text); break;
            case 3: logger.Warn(text); break;
            case 4: logger.Error(text); break;
            case 5: logger.Fatal(text); break;
            default: logger.Info(text); break;
        }
    }

    /// <summary>
    /// Registers a plugin-provided service in the host ABI service table.
    /// </summary>
    /// <param name="typeId">The ABI TypeId of the service contract.</param>
    /// <param name="service">The service object supplied by the plugin.</param>
    /// <returns>An ABI call result describing success or validation failure.</returns>
    [UnmanagedCallersOnly]
    private static PrismAbiCallResult ProvideService(ulong typeId, PrismAbiObject service)
    {
        if (typeId == 0 || service.Handle == 0)
        {
            return PrismAbiCallResult.Fail(PrismAbiStatus.InvalidArgument, "Invalid service ABI object.");
        }

        if (!ServicesByTypeId.TryAdd(typeId, service))
        {
            return PrismAbiCallResult.Fail(PrismAbiStatus.InvalidArgument, $"Service TypeId 0x{typeId:X16} is already registered.");
        }

        return PrismAbiCallResult.Ok();
    }

    /// <summary>
    /// Resolves a service from the host ABI service table.
    /// </summary>
    /// <param name="typeId">The ABI TypeId of the requested service contract.</param>
    /// <returns>An ABI call result containing the service object, or an error when it is missing.</returns>
    [UnmanagedCallersOnly]
    private static PrismAbiCallResult ResolveService(ulong typeId)
    {
        if (!ServicesByTypeId.TryGetValue(typeId, out var service))
        {
            return PrismAbiCallResult.Fail(PrismAbiStatus.MissingType, $"No service registered for TypeId 0x{typeId:X16}.");
        }

        return PrismAbiCallResult.Ok(new PrismAbiValue
        {
            Kind = PrismAbiValueKind.Object,
            Object = service
        });
    }
}
