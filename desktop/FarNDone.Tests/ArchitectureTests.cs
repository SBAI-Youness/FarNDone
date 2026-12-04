using System.Xml.Linq;

namespace FarNDone.Tests;

/// <summary>
/// Checks the rules of docs/ARCHITECTURE.md automatically, so nobody can break them by accident.
/// It reads the project files (.csproj) and the C# files from disk.
/// </summary>
public class ArchitectureTests
{
    // The desktop/ folder: we walk up from the test's bin folder until we find the solution file
    private static readonly DirectoryInfo DesktopFolder = FindDesktopFolder();

    [Theory]
    [InlineData("FarNDone.Core")]                               // Core depends on nothing
    [InlineData("FarNDone.Server", "FarNDone.Core")]            // Server only knows Core
    [InlineData("FarNDone.Platform.Linux", "FarNDone.Core")]    // Platforms only know Core
    [InlineData("FarNDone.Platform.Windows", "FarNDone.Core")]
    public void Project_ReferencesOnlyAllowedProjects(string project, params string[] allowed)
    {
        var references = ProjectReferences(project);

        Assert.Equal(allowed.OrderBy(x => x), references.OrderBy(x => x));
    }

    [Theory]
    [InlineData("FarNDone.Core")]
    [InlineData("FarNDone.Server")]
    public void SharedCode_NeverChecksTheOperatingSystem(string project)
    {
        // The Linux / Windows choice is made only once, in FarNDone.Desktop at startup
        var offenders = CSharpFiles(project)
            .Where(file => File.ReadAllText(file.FullName).Contains("OperatingSystem.Is"))
            .Select(file => file.Name)
            .ToList();

        Assert.Empty(offenders);
    }

    private static List<string> ProjectReferences(string project)
    {
        var csproj = Path.Combine(DesktopFolder.FullName, project, project + ".csproj");
        return XDocument.Load(csproj)
            .Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')))
            .ToList();
    }

    private static IEnumerable<FileInfo> CSharpFiles(string project)
    {
        var folder = new DirectoryInfo(Path.Combine(DesktopFolder.FullName, project));
        // bin/ and obj/ contain generated files, not our code
        return folder.EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(f => !f.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.FullName.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));
    }

    private static DirectoryInfo FindDesktopFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "FarNDone.slnx")))
        {
            folder = folder.Parent;
        }
        return folder ?? throw new InvalidOperationException("FarNDone.slnx not found above " + AppContext.BaseDirectory);
    }
}