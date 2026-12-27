#if ENABLE_STEAMWORKS
using System.Runtime.InteropServices;
using Godot;
using Steamworks;
using Environment = System.Environment;
#endif

namespace Framework.Network;

/// <summary>
///     Handles native Steamworks library synchronisation and resolution across desktop platforms.
/// </summary>
public static class SteamNativeLoader
{
    private const string WindowsLibraryFileName = "steam_api64.dll";
    private const string LinuxLibraryFileName = "libsteam_api.so";
    private const string MacOsLibraryFileName = "libsteam_api.dylib";

    public static string GetLibraryFileName(bool isWindows, bool isLinux, bool isMacOs)
    {
        if (isWindows) return WindowsLibraryFileName;
        if (isLinux) return LinuxLibraryFileName;
        if (isMacOs) return MacOsLibraryFileName;
        return WindowsLibraryFileName;
    }

#if ENABLE_STEAMWORKS
    private static bool _nativeLoaded;
    private static IntPtr _nativeHandle;
    private static bool _resolverConfigured;

    private static string SteamLibraryFileName =>
        GetLibraryFileName(OperatingSystem.IsWindows(), OperatingSystem.IsLinux(), OperatingSystem.IsMacOS());

    public static void EnsureReady()
    {
        EnsureSteamFilesSynchronized();
        EnsureNativeLibraryLoaded();
    }

    private static string TryGetExecutableDirectory()
    {
        try
        {
            return OS.GetExecutablePath().GetBaseDir();
        }
        catch (Exception exception)
        {
            _ = exception;
            return string.Empty;
        }
    }

    private static string[] GetNativeSearchDirectories()
    {
        string executableDirectory = TryGetExecutableDirectory();
        string assemblyDirectory = Path.GetDirectoryName(typeof(SteamTransport).Assembly.Location) ?? string.Empty;
        string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
        string currentDirectory = Environment.CurrentDirectory;

        if (!OperatingSystem.IsMacOS() || string.IsNullOrEmpty(executableDirectory))
            return [executableDirectory, assemblyDirectory, baseDirectory, currentDirectory];

        return
        [
            executableDirectory,
            Path.GetFullPath(Path.Combine(executableDirectory, "..", "Frameworks")),
            Path.GetFullPath(Path.Combine(executableDirectory, "..", "Resources")),
            assemblyDirectory,
            baseDirectory,
            currentDirectory
        ];
    }

    private static bool IsSteamLibraryName(string name) =>
        name.Equals("steam_api64", StringComparison.OrdinalIgnoreCase) ||
        name.Equals(WindowsLibraryFileName, StringComparison.OrdinalIgnoreCase) ||
        name.Equals("libsteam_api", StringComparison.OrdinalIgnoreCase) ||
        name.Equals(LinuxLibraryFileName, StringComparison.OrdinalIgnoreCase) ||
        name.Equals(MacOsLibraryFileName, StringComparison.OrdinalIgnoreCase) ||
        name.Equals("steam_api", StringComparison.OrdinalIgnoreCase);

    private static bool TryLoadNativeFromDirectories(string[] searchDirectories, out IntPtr handle)
    {
        string libraryFileName = SteamLibraryFileName;
        foreach (string directory in searchDirectories)
        {
            if (string.IsNullOrEmpty(directory)) continue;

            string candidate = Path.Combine(directory, libraryFileName);
            if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out handle)) return true;
        }

        handle = IntPtr.Zero;
        return false;
    }

    private static void ConfigureDllImportResolver(string[] searchDirectories)
    {
        if (_resolverConfigured) return;
        _resolverConfigured = true;

        try
        {
            NativeLibrary.SetDllImportResolver(typeof(SteamClient).Assembly, (name, _, _) =>
            {
                if (!IsSteamLibraryName(name))
                    return IntPtr.Zero;

                if (_nativeLoaded && _nativeHandle != IntPtr.Zero) return _nativeHandle;

                if (!TryLoadNativeFromDirectories(searchDirectories, out IntPtr handle)) return IntPtr.Zero;

                _nativeHandle = handle;
                _nativeLoaded = true;
                return handle;
            });
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }

    private static void EnsureNativeLibraryLoaded()
    {
        if (_nativeLoaded && _nativeHandle != IntPtr.Zero) return;

        string[] searchDirectories = GetNativeSearchDirectories();
        if (TryLoadNativeFromDirectories(searchDirectories, out IntPtr handle) ||
            NativeLibrary.TryLoad(SteamLibraryFileName, typeof(SteamTransport).Assembly, null, out handle))
        {
            _nativeHandle = handle;
            _nativeLoaded = true;
        }

        ConfigureDllImportResolver(searchDirectories);
    }

    private static void EnsureSteamFilesSynchronized()
    {
        if (OperatingSystem.IsMacOS()) return;

        try
        {
            string executableDirectory = TryGetExecutableDirectory();
            string assemblyDirectory = Path.GetDirectoryName(typeof(SteamTransport).Assembly.Location) ?? string.Empty;
            if (string.IsNullOrEmpty(executableDirectory) ||
                string.IsNullOrEmpty(assemblyDirectory) ||
                executableDirectory == assemblyDirectory)
                return;

            string libraryFileName = SteamLibraryFileName;
            string executableLibraryPath = Path.Combine(executableDirectory, libraryFileName);
            string assemblyLibraryPath = Path.Combine(assemblyDirectory, libraryFileName);

            if (!File.Exists(executableLibraryPath) && File.Exists(assemblyLibraryPath))
                File.Copy(assemblyLibraryPath, executableLibraryPath, true);
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }
#endif
}
