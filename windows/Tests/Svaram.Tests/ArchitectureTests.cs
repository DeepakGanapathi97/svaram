using System.Xml.Linq;
using Svaram.Stores;
using Xunit;

namespace Svaram.Tests;

/// <summary>Verifies project layering, target frameworks, package boundaries, and solution membership.</summary>
public sealed class ArchitectureTests
{
    private static readonly string[] ExpectedSourcesProjects =
    [
        "Sources/Backend/Models/Svaram.Models.csproj",
        "Sources/Backend/Stores/Svaram.Stores.csproj",
        "Sources/Backend/AI/Svaram.AI.csproj",
        "Sources/Backend/Audio/Svaram.Audio.csproj",
        "Sources/Backend/System/Svaram.System.csproj",
        "Sources/Backend/State/Svaram.State.csproj",
        "Sources/Backend/Platform/Svaram.Platform.csproj",
        "Sources/Frontend/Design/Svaram.Design.csproj",
        "Sources/Frontend/Components/Svaram.Components.csproj",
        "Sources/Frontend/Features/Svaram.Features.csproj",
        "Sources/App/Svaram.App.csproj",
    ];

    private static readonly string[] PortableProjects =
    [
        "Sources/Backend/Models/Svaram.Models.csproj",
        "Sources/Backend/Stores/Svaram.Stores.csproj",
        "Sources/Backend/AI/Svaram.AI.csproj",
        "Sources/Backend/Audio/Svaram.Audio.csproj",
        "Sources/Backend/System/Svaram.System.csproj",
        "Sources/Backend/State/Svaram.State.csproj",
    ];

    private static readonly Dictionary<string, HashSet<string>> AllowedReferences = new(StringComparer.Ordinal)
    {
        ["Svaram.Models"] = [],
        ["Svaram.Stores"] = ["Svaram.Models"],
        ["Svaram.AI"] = ["Svaram.Models"],
        ["Svaram.Audio"] = ["Svaram.Models"],
        ["Svaram.System"] = ["Svaram.Models"],
        ["Svaram.State"] = ["Svaram.Models", "Svaram.Stores", "Svaram.AI", "Svaram.Audio", "Svaram.System"],
        ["Svaram.Platform"] = ["Svaram.Models", "Svaram.Audio", "Svaram.System"],
        ["Svaram.Design"] = [],
        ["Svaram.Components"] = ["Svaram.Design", "Svaram.Models"],
        ["Svaram.Features"] = ["Svaram.Design", "Svaram.Components", "Svaram.Models", "Svaram.State"],
        ["Svaram.App"] =
        [
            "Svaram.Models",
            "Svaram.Stores",
            "Svaram.AI",
            "Svaram.Audio",
            "Svaram.System",
            "Svaram.State",
            "Svaram.Platform",
            "Svaram.Design",
            "Svaram.Components",
            "Svaram.Features",
        ],
    };

    /// <summary>Asserts every Sources project matches the allowed ProjectReference set exactly in both directions.</summary>
    [Fact]
    public void ProjectReferencesMatchArchitectureTable()
    {
        string windowsRoot = FindWindowsRoot();
        Dictionary<string, ProjectInfo> projects = LoadSourcesProjects(windowsRoot);

        foreach (string expectedPath in ExpectedSourcesProjects)
        {
            string expectedName = Path.GetFileNameWithoutExtension(expectedPath);
            Assert.True(
                projects.ContainsKey(expectedName),
                $"Expected project '{expectedName}' at '{expectedPath}' was not found under Sources/.");
        }

        foreach ((string projectName, ProjectInfo info) in projects)
        {
            Assert.True(
                AllowedReferences.TryGetValue(projectName, out HashSet<string>? expectedRefs),
                $"Unexpected project '{projectName}' ({info.RelativePath}) is not listed in the architecture table.");

            string[] missingRefs = expectedRefs.Except(info.ProjectReferences, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            string[] extraRefs = info.ProjectReferences.Except(expectedRefs, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();

            Assert.True(
                missingRefs.Length == 0 && extraRefs.Length == 0,
                $"Project '{projectName}' has mismatched ProjectReferences. Missing: [{string.Join(", ", missingRefs)}]. Unexpected: [{string.Join(", ", extraRefs)}].");
        }
    }

    /// <summary>Asserts all six portable backend projects target exactly net10.0.</summary>
    [Fact]
    public void PortableProjectsTargetNet10()
    {
        string windowsRoot = FindWindowsRoot();
        Dictionary<string, ProjectInfo> projects = LoadSourcesProjects(windowsRoot);

        foreach (string portablePath in PortableProjects)
        {
            string projectName = Path.GetFileNameWithoutExtension(portablePath);
            Assert.True(
                projects.TryGetValue(projectName, out ProjectInfo? info),
                $"Portable project '{projectName}' ({portablePath}) is missing.");

            Assert.True(
                string.Equals(info.TargetFramework, "net10.0", StringComparison.Ordinal),
                $"Portable project '{projectName}' must target 'net10.0', but targets '{info.TargetFramework ?? "<missing>"}'.");

            Assert.True(
                string.IsNullOrWhiteSpace(info.TargetFrameworks),
                $"Portable project '{projectName}' must declare single TargetFramework 'net10.0', not TargetFrameworks '{info.TargetFrameworks}'.");
        }
    }

    /// <summary>Asserts only Svaram.Platform references Microsoft.Windows.CsWin32.</summary>
    [Fact]
    public void OnlyPlatformReferencesCsWin32()
    {
        string windowsRoot = FindWindowsRoot();
        Dictionary<string, ProjectInfo> projects = LoadSourcesProjects(windowsRoot);

        Assert.True(
            projects.TryGetValue("Svaram.Platform", out ProjectInfo? platformInfo),
            "Expected project 'Svaram.Platform' was not found under Sources/.");

        Assert.True(
            platformInfo.PackageReferences.Contains("Microsoft.Windows.CsWin32"),
            "Project 'Svaram.Platform' must reference 'Microsoft.Windows.CsWin32'.");

        foreach ((string projectName, ProjectInfo info) in projects)
        {
            if (string.Equals(projectName, "Svaram.Platform", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.False(
                info.PackageReferences.Contains("Microsoft.Windows.CsWin32"),
                $"Project '{projectName}' must not reference 'Microsoft.Windows.CsWin32' (allowed only in 'Svaram.Platform').");
        }
    }

    /// <summary>Asserts Frontend and non-App portable projects respect Platform and AI isolation boundaries.</summary>
    [Fact]
    public void LayerBoundariesForbidPlatformAndAI()
    {
        string windowsRoot = FindWindowsRoot();
        Dictionary<string, ProjectInfo> projects = LoadSourcesProjects(windowsRoot);

        foreach (string expectedPath in ExpectedSourcesProjects)
        {
            string expectedName = Path.GetFileNameWithoutExtension(expectedPath);
            Assert.True(
                projects.ContainsKey(expectedName),
                $"Expected project '{expectedName}' at '{expectedPath}' was not found under Sources/.");
        }

        foreach ((string projectName, ProjectInfo info) in projects)
        {
            if (string.Equals(projectName, "Svaram.App", StringComparison.Ordinal))
            {
                continue;
            }

            if (info.RelativePath.StartsWith("Sources/Frontend/", StringComparison.Ordinal))
            {
                Assert.False(
                    info.ProjectReferences.Contains("Svaram.Platform"),
                    $"Frontend project '{projectName}' must not reference 'Svaram.Platform'.");
                Assert.False(
                    info.ProjectReferences.Contains("Svaram.AI"),
                    $"Frontend project '{projectName}' must not reference 'Svaram.AI'.");
                Assert.False(
                    info.PackageReferences.Any(p => p.StartsWith("System.Net", StringComparison.OrdinalIgnoreCase)),
                    $"Frontend project '{projectName}' must not reference networking packages.");
            }
            else
            {
                Assert.False(
                    info.ProjectReferences.Contains("Svaram.Platform"),
                    $"Backend project '{projectName}' must not reference 'Svaram.Platform'.");

                if (!string.Equals(projectName, "Svaram.State", StringComparison.Ordinal))
                {
                    Assert.False(
                        info.ProjectReferences.Contains("Svaram.AI"),
                        $"Project '{projectName}' must not reference 'Svaram.AI' (allowed only in 'Svaram.State' and 'Svaram.App').");
                }
            }
        }
    }

    /// <summary>Asserts Svaram.slnx contains every Sources project and Svaram.Portable.slnx matches the portable subset plus Svaram.Tests.</summary>
    [Fact]
    public void SolutionsContainExpectedProjects()
    {
        string windowsRoot = FindWindowsRoot();
        Dictionary<string, ProjectInfo> sourcesProjects = LoadSourcesProjects(windowsRoot);

        HashSet<string> fullSolutionPaths = LoadSolutionProjects(Path.Combine(windowsRoot, "Svaram.slnx"));
        HashSet<string> portableSolutionPaths = LoadSolutionProjects(Path.Combine(windowsRoot, "Svaram.Portable.slnx"));

        foreach (string expectedSource in ExpectedSourcesProjects)
        {
            Assert.True(
                fullSolutionPaths.Contains(expectedSource),
                $"Solution 'Svaram.slnx' is missing Sources project '{expectedSource}'.");
        }

        foreach (ProjectInfo info in sourcesProjects.Values)
        {
            Assert.True(
                fullSolutionPaths.Contains(info.RelativePath),
                $"Solution 'Svaram.slnx' is missing discovered Sources project '{info.RelativePath}'.");
        }

        HashSet<string> expectedPortable = new(PortableProjects, StringComparer.Ordinal)
        {
            "Tests/Svaram.Tests/Svaram.Tests.csproj",
        };

        string[] missingPortable = expectedPortable.Except(portableSolutionPaths, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        string[] extraPortable = portableSolutionPaths.Except(expectedPortable, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();

        Assert.True(
            missingPortable.Length == 0 && extraPortable.Length == 0,
            $"Solution 'Svaram.Portable.slnx' must list exactly the 6 portable projects and 'Tests/Svaram.Tests/Svaram.Tests.csproj'. Missing: [{string.Join(", ", missingPortable)}]. Extra: [{string.Join(", ", extraPortable)}].");
    }

    /// <summary>Asserts no non-fixture file in windows/ contains literal competitor terms checked by the pre-push hygiene gate.</summary>
    [Fact]
    public void WindowsTreeContainsNoLiteralCompetitorNames()
    {
        string windowsRoot = FindWindowsRoot();
        string[] forbiddenTerms = [.. DictionaryStore.BannedTokens, string.Concat("elo", "quent")];
        HashSet<string> excludedDirectories = new(StringComparer.OrdinalIgnoreCase)
        {
            "bin",
            "obj",
            "TestResults",
        };
        HashSet<string> binaryExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".gz", ".png", ".ico", ".ttf", ".otf", ".wav", ".mp3", ".m4a",
            ".aac", ".zip", ".dll", ".exe", ".pdb", ".winmd", ".pri", ".xbf",
        };

        List<string> hits = [];
        foreach (string filePath in EnumerateHygieneFiles(windowsRoot, windowsRoot, excludedDirectories, binaryExtensions))
        {
            string relativePath = Path.GetRelativePath(windowsRoot, filePath).Replace('\\', '/');
            string[] lines = File.ReadAllLines(filePath);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                foreach (string term in forbiddenTerms)
                {
                    if (line.Contains(term, StringComparison.OrdinalIgnoreCase))
                    {
                        hits.Add($"{relativePath}:{i + 1}");
                        break;
                    }
                }
            }
        }

        Assert.True(
            hits.Count == 0,
            $"Found literal competitor terms in windows/: {string.Join(", ", hits)}");
    }

    /// <summary>Asserts StudioView removes Ctrl+Shift+D and renders the user's selected hotkey badge and hold/double-tap instructions dynamically.</summary>
    [Fact]
    public void StudioViewReliesOnSelectedHotkeyWithoutCtrlShiftD()
    {
        string windowsRoot = FindWindowsRoot();
        string studioPath = Path.Combine(windowsRoot, "Sources", "Frontend", "Features", "Studio", "StudioView.cs");
        string source = File.ReadAllText(studioPath);

        Assert.DoesNotContain("VirtualKey.D", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Ctrl+Shift+D", source, StringComparison.Ordinal);
        Assert.DoesNotContain("""["Ctrl", "Shift", "D"]""", source, StringComparison.Ordinal);

        Assert.Contains("_appState.SelectedHotkey.GetPillBadge()", source, StringComparison.Ordinal);
        Assert.Contains("Hold to dictate here or in any other app, release to finish, or double-tap to lock", source, StringComparison.Ordinal);
        Assert.Contains("hold to speak, double-tap to lock", source, StringComparison.Ordinal);
        Assert.Contains("_emptyTitleText", source, StringComparison.Ordinal);

        HashSet<string> badges = new(StringComparer.Ordinal);
        foreach (Svaram.Models.HotkeyOption option in Svaram.Models.HotkeyOptionExtensions.AllCases)
        {
            string badge = Svaram.Models.HotkeyOptionExtensions.GetPillBadge(option);
            Assert.False(string.IsNullOrWhiteSpace(badge));
            Assert.True(badges.Add(badge), $"Duplicate Windows pill badge '{badge}'.");
        }
    }

    private static IEnumerable<string> EnumerateHygieneFiles(
        string windowsRoot,
        string directory,
        HashSet<string> excludedDirectories,
        HashSet<string> binaryExtensions)
    {
        foreach (string filePath in Directory.EnumerateFiles(directory))
        {
            string fileName = Path.GetFileName(filePath);
            string ext = Path.GetExtension(filePath);
            if (string.Equals(fileName, ".DS_Store", StringComparison.OrdinalIgnoreCase)
                || binaryExtensions.Contains(ext))
            {
                continue;
            }

            string relativePath = Path.GetRelativePath(windowsRoot, filePath).Replace('\\', '/');
            if (relativePath.StartsWith("Tests/Fixtures/", StringComparison.OrdinalIgnoreCase)
                && ext.Equals(".gz", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return filePath;
        }

        foreach (string subDir in Directory.EnumerateDirectories(directory))
        {
            string name = Path.GetFileName(subDir);
            if (name.StartsWith('.') || excludedDirectories.Contains(name))
            {
                continue;
            }

            foreach (string nested in EnumerateHygieneFiles(windowsRoot, subDir, excludedDirectories, binaryExtensions))
            {
                yield return nested;
            }
        }
    }

    private static string FindWindowsRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Svaram.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate 'Svaram.slnx' walking up from '{AppContext.BaseDirectory}'.");
    }

    private static Dictionary<string, ProjectInfo> LoadSourcesProjects(string windowsRoot)
    {
        string sourcesDir = Path.Combine(windowsRoot, "Sources");
        var result = new Dictionary<string, ProjectInfo>(StringComparer.Ordinal);
        if (!Directory.Exists(sourcesDir))
        {
            return result;
        }

        foreach (string csprojPath in Directory.EnumerateFiles(sourcesDir, "*.csproj", SearchOption.AllDirectories))
        {
            XDocument doc = XDocument.Load(csprojPath);
            string projectName = Path.GetFileNameWithoutExtension(csprojPath);
            string relativePath = Path.GetRelativePath(windowsRoot, csprojPath).Replace('\\', '/');

            string? targetFramework = doc.Descendants()
                .FirstOrDefault(e => e.Name.LocalName == "TargetFramework")
                ?.Value.Trim();

            string? targetFrameworks = doc.Descendants()
                .FirstOrDefault(e => e.Name.LocalName == "TargetFrameworks")
                ?.Value.Trim();

            HashSet<string> projectRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "ProjectReference")
                .Select(e => e.Attribute("Include")?.Value)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => Path.GetFileNameWithoutExtension(v!.Replace('\\', '/')))
                .ToHashSet(StringComparer.Ordinal);

            HashSet<string> packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference")
                .Select(e => e.Attribute("Include")?.Value)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v!.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            result.Add(
                projectName,
                new ProjectInfo(relativePath, targetFramework, targetFrameworks, projectRefs, packageRefs));
        }

        return result;
    }

    private static HashSet<string> LoadSolutionProjects(string slnxPath)
    {
        Assert.True(File.Exists(slnxPath), $"Solution file '{slnxPath}' was not found.");
        XDocument doc = XDocument.Load(slnxPath);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "Project")
            .Select(e => e.Attribute("Path")?.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!.Trim().Replace('\\', '/'))
            .ToHashSet(StringComparer.Ordinal);
    }

    private sealed record ProjectInfo(
        string RelativePath,
        string? TargetFramework,
        string? TargetFrameworks,
        HashSet<string> ProjectReferences,
        HashSet<string> PackageReferences);
}
