using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;
using Svaram.Audio;

namespace Svaram.Platform;

internal sealed class WindowsMicrophonePrivacyReader : IMicrophonePrivacyReader
{
    private const string ConsentStoreMicrophonePath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
    private const string ConsentStoreNonPackagedPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged";
    private const string ConsentValueName = "Value";

    public MicrophonePermissionState ReadConsentState()
    {
        if (!OperatingSystem.IsWindows())
        {
            return MicrophonePermissionState.Unknown;
        }

        return ReadFromRegistry();
    }

    internal static MicrophonePermissionState EvaluateConsentValues(params string?[] orderedConsentValues)
    {
        bool sawAllow = false;
        foreach (string? raw in orderedConsentValues)
        {
            string? value = raw?.Trim();
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            if (string.Equals(value, "Deny", StringComparison.OrdinalIgnoreCase))
            {
                return MicrophonePermissionState.Denied;
            }

            if (string.Equals(value, "Allow", StringComparison.OrdinalIgnoreCase))
            {
                sawAllow = true;
            }
        }

        return sawAllow ? MicrophonePermissionState.Granted : MicrophonePermissionState.Unknown;
    }

    internal static string? TryBuildPerAppSubkeyName(string? processPath)
    {
        if (string.IsNullOrWhiteSpace(processPath))
        {
            return null;
        }

        return processPath.Trim().Replace('\\', '#');
    }

    [SupportedOSPlatform("windows")]
    private static MicrophonePermissionState ReadFromRegistry()
    {
        string? lkmGlobal = ReadConsentValue(RegistryHive.LocalMachine, ConsentStoreMicrophonePath);
        string? lkmNonPackaged = ReadConsentValue(RegistryHive.LocalMachine, ConsentStoreNonPackagedPath);
        string? hkcuGlobal = ReadConsentValue(RegistryHive.CurrentUser, ConsentStoreMicrophonePath);
        string? hkcuNonPackaged = ReadConsentValue(RegistryHive.CurrentUser, ConsentStoreNonPackagedPath);

        string? perAppKeyName = TryBuildPerAppSubkeyName(Environment.ProcessPath);
        string? hkcuPerApp = perAppKeyName is null
            ? null
            : ReadConsentValue(RegistryHive.CurrentUser, $"{ConsentStoreNonPackagedPath}\\{perAppKeyName}");

        return EvaluateConsentValues(lkmGlobal, lkmNonPackaged, hkcuGlobal, hkcuNonPackaged, hkcuPerApp);
    }

    [SupportedOSPlatform("windows")]
    private static string? ReadConsentValue(RegistryHive hive, string subKeyPath)
    {
        try
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
            using RegistryKey? subKey = baseKey.OpenSubKey(subKeyPath, writable: false);
            return subKey?.GetValue(ConsentValueName) as string;
        }
        catch (SecurityException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
