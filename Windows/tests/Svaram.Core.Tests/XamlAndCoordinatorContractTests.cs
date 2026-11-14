using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Xunit;

namespace Svaram.Core.Tests;

/// <summary>
/// Static and reflection-backed contract tests verifying that EVERY WPF XAML Binding property and ICommand
/// references an existing public property on SvaramCoordinator / DictationCardViewModel / SelectableStylePresetViewModel / PillIndicatorState,
/// and that zero competitor terms or Track 2 remnants appear in Windows source files.
/// </summary>
public sealed partial class XamlAndCoordinatorContractTests
{
    private static string FindWindowsRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "Windows");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "Svaram.slnx")))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Windows/Svaram.slnx root directory.");
    }

    [GeneratedRegex(@"\{Binding\s+(?:Path=)?([A-Za-z_][A-Za-z0-9_]*)(?:\.([A-Za-z_][A-Za-z0-9_]*))?[^}]*\}")]
    private static partial Regex XamlBindingRegex();

    [Fact]
    public void EveryXamlBindingProperty_ResolvesOnTargetViewModels()
    {
        string winRoot = FindWindowsRoot();
        string appDir = Path.Combine(winRoot, "src", "Svaram.App");
        string[] xamlFiles = Directory.GetFiles(appDir, "*.xaml", SearchOption.AllDirectories);
        Assert.True(xamlFiles.Length >= 7);

        var knownCoordinatorProps = typeof(SvaramCoordinator)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(p => p.Name, p => p.PropertyType, StringComparer.Ordinal);
        var knownCardProps = typeof(DictationCardViewModel)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(p => p.Name, p => p.PropertyType, StringComparer.Ordinal);
        var knownPresetProps = typeof(SelectableStylePresetViewModel)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(p => p.Name, p => p.PropertyType, StringComparer.Ordinal);

        var knownAll = new HashSet<string>(knownCoordinatorProps.Keys, StringComparer.Ordinal);
        foreach (string k in knownCardProps.Keys) knownAll.Add(k);
        foreach (string k in knownPresetProps.Keys) knownAll.Add(k);

        // Allowed framework-level ElementName properties
        HashSet<string> ignoredElementProps = new(["Text"], StringComparer.Ordinal);

        List<string> missing = [];
        foreach (string xamlFile in xamlFiles)
        {
            string content = File.ReadAllText(xamlFile);
            string rel = Path.GetRelativePath(winRoot, xamlFile);

            foreach (Match m in XamlBindingRegex().Matches(content))
            {
                string fullMatch = m.Value;
                if (fullMatch.Contains("ElementName=", StringComparison.Ordinal))
                {
                    continue;
                }
                string prop = m.Groups[1].Value;
                if (prop is "DataContext" or "Converter" or "StringFormat" or "RelativeSource" or "Source" or "Mode" or "FallbackValue" or "TargetNullValue" or "UpdateSourceTrigger" || ignoredElementProps.Contains(prop))
                {
                    continue;
                }

                // When DataContext.Foo is matched, check Foo
                string targetProp = prop;
                if (fullMatch.Contains("DataContext.", StringComparison.Ordinal) && m.Groups[2].Success)
                {
                    targetProp = m.Groups[2].Value;
                }

                if (!knownAll.Contains(targetProp))
                {
                    missing.Add($"{rel}: {{Binding {targetProp}}} (from {fullMatch})");
                }
                else if (m.Groups[2].Success && !fullMatch.Contains("DataContext.", StringComparison.Ordinal))
                {
                    // Verify nested property like PillState.Headline or TodayUsage.FormattedDuration
                    string sub = m.Groups[2].Value;
                    if (knownCoordinatorProps.TryGetValue(prop, out Type? parentType))
                    {
                        Assert.True(parentType.GetProperty(sub, BindingFlags.Public | BindingFlags.Instance) != null,
                            $"{rel}: Nested property {prop}.{sub} does not exist on {parentType.Name}");
                    }
                }
            }
        }

        Assert.True(missing.Count == 0, "Missing ViewModel properties bound in XAML:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void WindowsSourceAndPackaging_ContainZeroCompetitorTokensOrTrack2Protocols()
    {
        string winRoot = FindWindowsRoot();
        string[] forbiddenTokens =
        [
            Encoding.UTF8.GetString(Convert.FromBase64String("d2lzcHI=")),
            Encoding.UTF8.GetString(Convert.FromBase64String("d2hpc3BlciBmbG93")),
            Encoding.UTF8.GetString(Convert.FromBase64String("d2hpc3BlcmZsb3c=")),
            Encoding.UTF8.GetString(Convert.FromBase64String("Zmxvdy12MQ==")),
            Encoding.UTF8.GetString(Convert.FromBase64String("c3ZhcmFtOi8v")) // Track 2 protocol URI
        ];

        string[] files = Directory.GetFiles(Path.Combine(winRoot, "src"), "*.*", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Path.Combine(winRoot, "packaging"), "*.*", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                        !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => Path.GetExtension(f) is ".cs" or ".xaml" or ".appxmanifest" or ".ps1" or ".appinstaller" or ".manifest")
            .ToArray();

        List<string> hits = [];
        foreach (string file in files)
        {
            string text = File.ReadAllText(file).ToLowerInvariant();
            foreach (string tok in forbiddenTokens)
            {
                if (text.Contains(tok, StringComparison.Ordinal))
                {
                    hits.Add($"{Path.GetRelativePath(winRoot, file)} matched forbidden token '{tok}'");
                }
            }
        }

        Assert.True(hits.Count == 0, "Forbidden tokens found in Windows/src or packaging:\n" + string.Join("\n", hits));
    }

    [GeneratedRegex(@"\{StaticResource\s+([A-Za-z_][A-Za-z0-9_]*)\}")]
    private static partial Regex StaticResourceRegex();

    [GeneratedRegex(@"x:Key=""([A-Za-z_][A-Za-z0-9_]*)""")]
    private static partial Regex ResourceKeyRegex();

    [Fact]
    public void EveryStaticResourceKeyAndWindowsCopyParity_AreValid()
    {
        string winRoot = FindWindowsRoot();
        string appDir = Path.Combine(winRoot, "src", "Svaram.App");

        string[] resourceFiles = [Path.Combine(appDir, "App.xaml"), Path.Combine(appDir, "Theme", "SvaramTheme.xaml")];
        HashSet<string> definedKeys = new(StringComparer.Ordinal);
        foreach (string rf in resourceFiles)
        {
            Assert.True(File.Exists(rf), $"Missing resource file {rf}");
            foreach (Match m in ResourceKeyRegex().Matches(File.ReadAllText(rf)))
            {
                definedKeys.Add(m.Groups[1].Value);
            }
        }

        List<string> missingResources = [];
        List<string> macCopyLeaks = [];
        string[] xamlFiles = Directory.GetFiles(appDir, "*.xaml", SearchOption.AllDirectories);
        foreach (string xamlFile in xamlFiles)
        {
            string rel = Path.GetRelativePath(winRoot, xamlFile);
            string text = File.ReadAllText(xamlFile);
            foreach (Match m in StaticResourceRegex().Matches(text))
            {
                string key = m.Groups[1].Value;
                if (!definedKeys.Contains(key))
                {
                    missingResources.Add($"{rel}: missing StaticResource '{key}'");
                }
            }
            if (text.Contains("your Mac", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Cmd+V", StringComparison.OrdinalIgnoreCase))
            {
                macCopyLeaks.Add($"{rel}: contains macOS-specific UI string");
            }
        }

        Assert.True(missingResources.Count == 0, "Missing XAML resources:\n" + string.Join("\n", missingResources));
        Assert.True(macCopyLeaks.Count == 0, "macOS copy leaks in Windows XAML:\n" + string.Join("\n", macCopyLeaks));
    }
}
