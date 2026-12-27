using Godot;

namespace Framework.Network;

/// <summary>
///     Holds Android's <c>WifiManager.MulticastLock</c> so Wi-Fi doesn't drop UDP discovery broadcasts.
/// </summary>
public static class AndroidMulticastLock
{
    private const string WifiServiceName = "wifi";
    private const string LockTag = "orbinaut_lan_discovery";

    private static readonly StringName AndroidRuntimeSingleton = "AndroidRuntime";
    private static readonly StringName GetApplicationContextMethod = "getApplicationContext";
    private static readonly StringName GetSystemServiceMethod = "getSystemService";
    private static readonly StringName CreateMulticastLockMethod = "createMulticastLock";
    private static readonly StringName SetReferenceCountedMethod = "setReferenceCounted";
    private static readonly StringName AcquireMethod = "acquire";
    private static readonly StringName IsHeldMethod = "isHeld";
    private static readonly StringName ReleaseMethod = "release";

    private static readonly Lock SyncLock = new();
    private static GodotObject? _multicastLock;

    public static void Acquire()
    {
        if (!OperatingSystem.IsAndroid() || !Engine.HasSingleton(AndroidRuntimeSingleton)) return;

        lock (SyncLock)
        {
            try
            {
                if (_multicastLock is null)
                {
                    GodotObject androidRuntime = Engine.GetSingleton(AndroidRuntimeSingleton);
                    GodotObject context = androidRuntime.Call(GetApplicationContextMethod).AsGodotObject();
                    GodotObject wifiManager = context.Call(GetSystemServiceMethod, WifiServiceName).AsGodotObject();
                    GodotObject multicastLock = wifiManager.Call(CreateMulticastLockMethod, LockTag).AsGodotObject();

                    multicastLock.Call(SetReferenceCountedMethod, false);
                    _multicastLock = multicastLock;
                }

                _multicastLock.Call(AcquireMethod);
            }
            catch (Exception exception)
            {
                _ = exception;
            }
        }
    }

    public static void Release()
    {
        lock (SyncLock)
        {
            if (_multicastLock is null) return;

            try
            {
                if (_multicastLock.Call(IsHeldMethod).AsBool())
                    _multicastLock.Call(ReleaseMethod);
            }
            catch (Exception exception)
            {
                _ = exception;
            }
            finally
            {
                _multicastLock = null;
            }
        }
    }
}
