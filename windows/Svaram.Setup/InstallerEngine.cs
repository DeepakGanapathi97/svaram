using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Svaram.Setup;

public sealed record InstallOptions(
    string InstallDir,
    bool CreateStartMenuShortcut = true,
    bool CreateDesktopShortcut = false,
    bool RegisterUninstall = true,
    bool LaunchAfterInstall = true,
    string? ExternalPayloadZip = null);

internal static class InstallerEngine
{
    public const string AppName = "Svaram";
    public const string AppVersion = "1.2.1";
    public const string Publisher = "Deepak Ganapathi";
    public const string ResourceName = "Svaram.Setup.Payload.zip";
    private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Svaram";

    private static readonly string[] StaleLocaleDirs =
    [
        "cs", "de", "es", "fr", "it", "ja", "ko", "pl", "pt-BR", "ru", "tr", "zh-Hans", "zh-Hant"
    ];

    public static string DefaultInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);

    public static bool HasPayload(string? externalZip = null)
    {
        if (!string.IsNullOrWhiteSpace(externalZip) && File.Exists(externalZip))
        {
            return true;
        }
        return Assembly.GetExecutingAssembly().GetManifestResourceInfo(ResourceName) != null;
    }

    public static void Install(InstallOptions options, IProgress<string>? progress = null)
    {
        if (!HasPayload(options.ExternalPayloadZip))
        {
            throw new InvalidOperationException("Installer payload archive is missing.");
        }

        string targetDir = Path.GetFullPath(options.InstallDir);
        progress?.Report("Stopping any running Svaram instances...");
        StopRunningProcesses();

        progress?.Report($"Preparing {targetDir}...");
        Directory.CreateDirectory(targetDir);
        foreach (string locale in StaleLocaleDirs)
        {
            string localeDir = Path.Combine(targetDir, locale);
            if (Directory.Exists(localeDir))
            {
                try { Directory.Delete(localeDir, recursive: true); } catch { }
            }
        }

        progress?.Report("Extracting Svaram v1.2.1 files...");
        using (Stream zipStream = OpenPayloadStream(options.ExternalPayloadZip))
        using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
        {
            archive.ExtractToDirectory(targetDir, overwriteFiles: true);
        }

        string exePath = Path.Combine(targetDir, "Svaram.exe");
        if (!File.Exists(exePath))
        {
            throw new FileNotFoundException("Extracted bundle does not contain Svaram.exe.", exePath);
        }

        progress?.Report("Writing uninstaller helper...");
        string uninstallScript = WriteUninstallScript(targetDir);

        if (options.CreateStartMenuShortcut)
        {
            progress?.Report("Creating Start Menu shortcut...");
            string startMenuDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft", "Windows", "Start Menu", "Programs");
            Directory.CreateDirectory(startMenuDir);
            CreateShortcut(Path.Combine(startMenuDir, "Svaram.lnk"), exePath, targetDir);
        }

        if (options.CreateDesktopShortcut)
        {
            progress?.Report("Creating Desktop shortcut...");
            string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (Directory.Exists(desktopDir))
            {
                CreateShortcut(Path.Combine(desktopDir, "Svaram.lnk"), exePath, targetDir);
            }
        }

        if (options.RegisterUninstall)
        {
            progress?.Report("Registering Windows Installed Apps entry...");
            RegisterUninstallEntry(targetDir, exePath, uninstallScript);
        }

        if (options.LaunchAfterInstall)
        {
            progress?.Report("Launching Svaram...");
            Process.Start(new ProcessStartInfo(exePath)
            {
                WorkingDirectory = targetDir,
                UseShellExecute = true
            });
        }

        progress?.Report("Svaram 1.2.1 installation complete.");
    }

    private static Stream OpenPayloadStream(string? externalZip)
    {
        if (!string.IsNullOrWhiteSpace(externalZip) && File.Exists(externalZip))
        {
            return File.OpenRead(externalZip);
        }
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' was not found.");
    }

    private static void StopRunningProcesses()
    {
        foreach (string procName in new[] { "Svaram", "Svara" })
        {
            foreach (Process p in Process.GetProcessesByName(procName))
            {
                try
                {
                    if (p.Id == Environment.ProcessId) continue;
                    p.Kill();
                    p.WaitForExit(1500);
                }
                catch
                {
                }
                finally
                {
                    p.Dispose();
                }
            }
        }
        Thread.Sleep(250);
    }

    private static string WriteUninstallScript(string targetDir)
    {
        string uninstallPath = Path.Combine(targetDir, "uninstall.ps1");
        string script = """
param([switch]$PurgeData)
$ErrorActionPreference = "SilentlyContinue"
Get-Process -Name Svaram, Svara -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$startMenuLink = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Svaram.lnk"
$desktopLink = Join-Path ([Environment]::GetFolderPath("DesktopDirectory")) "Svaram.lnk"
if (Test-Path $startMenuLink) { Remove-Item -Force $startMenuLink }
if (Test-Path $desktopLink) { Remove-Item -Force $desktopLink }

Remove-ItemProperty -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" -Name "Svaram" -ErrorAction SilentlyContinue
Remove-Item -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Svaram" -Recurse -Force -ErrorAction SilentlyContinue

if ($PurgeData) {
    $dataDir = Join-Path $env:LOCALAPPDATA "Svaram"
    if (Test-Path $dataDir) { Remove-Item -Recurse -Force $dataDir }
}

$installRoot = $PSScriptRoot
Start-Process powershell.exe -WindowStyle Hidden -ArgumentList @(
    "-NoProfile",
    "-Command",
    "Start-Sleep -Seconds 1; if (Test-Path '$installRoot') { Remove-Item -Recurse -Force '$installRoot' -ErrorAction SilentlyContinue }"
)
""";
        File.WriteAllText(uninstallPath, script, Encoding.UTF8);
        return uninstallPath;
    }

    private static void RegisterUninstallEntry(string targetDir, string exePath, string uninstallScript)
    {
        long totalBytes = 0;
        foreach (string file in Directory.EnumerateFiles(targetDir, "*", SearchOption.AllDirectories))
        {
            try { totalBytes += new FileInfo(file).Length; } catch { }
        }
        int estimatedKb = (int)Math.Max(1024, totalBytes / 1024);

        using RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegPath);
        key.SetValue("DisplayName", AppName, RegistryValueKind.String);
        key.SetValue("DisplayVersion", AppVersion, RegistryValueKind.String);
        key.SetValue("Publisher", Publisher, RegistryValueKind.String);
        key.SetValue("InstallLocation", targetDir, RegistryValueKind.String);
        key.SetValue("DisplayIcon", $"{exePath},0", RegistryValueKind.String);
        key.SetValue("UninstallString", $"powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{uninstallScript}\"", RegistryValueKind.String);
        key.SetValue("QuietUninstallString", $"powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{uninstallScript}\"", RegistryValueKind.String);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("EstimatedSize", estimatedKb, RegistryValueKind.DWord);
    }

    private static void CreateShortcut(string shortcutPath, string exePath, string workingDir)
    {
        Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) return;
        object? shellObj = Activator.CreateInstance(shellType);
        if (shellObj == null) return;

        dynamic shell = shellObj;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = exePath;
        shortcut.WorkingDirectory = workingDir;
        shortcut.Description = "Svaram — Voice-First Agent Prompt Architect";
        shortcut.IconLocation = $"{exePath},0";
        shortcut.Save();
    }
}
