using System.Xml.Linq;
using Xunit;

namespace ZoeNurAnalytics.Tests.Architecture;

/// <summary>
/// Katman kuralını csproj dosyalarındaki ProjectReference'lardan doğrular.
/// (Derlenmiş derlemeye bakmak yetmez: derleyici kullanılmayan referansı yazmaz.)
/// </summary>
public class LayerDependencyTests
{
    private static readonly Dictionary<string, string[]> AllowedReferences = new()
    {
        ["ZoeNurAnalytics.Entity"] = [],
        ["ZoeNurAnalytics.DataAccess"] = ["ZoeNurAnalytics.Entity"],
        ["ZoeNurAnalytics.Business"] = ["ZoeNurAnalytics.DataAccess", "ZoeNurAnalytics.Entity"],
        ["ZoeNurAnalytics.API"] = ["ZoeNurAnalytics.Business", "ZoeNurAnalytics.Entity"],
        ["ZoeNurAnalytics.WebUI"] = ["ZoeNurAnalytics.Entity"],
    };

    private static string FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ZoeNurAnalytics.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("ZoeNurAnalytics.sln bulunamadı.");
    }

    private static string[] ReadProjectReferences(string project)
    {
        var csproj = Path.Combine(FindSolutionRoot(), "src", project, project + ".csproj");
        return XDocument.Load(csproj)
            .Descendants("ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension(e.Attribute("Include")!.Value))
            .OrderBy(n => n)
            .ToArray();
    }

    public static TheoryData<string> Projects => new(AllowedReferences.Keys);

    [Theory]
    [MemberData(nameof(Projects))]
    public void Project_ReferencesOnlyAllowedLayers(string project)
    {
        var actual = ReadProjectReferences(project);
        var expected = AllowedReferences[project].OrderBy(n => n).ToArray();

        Assert.Equal(expected, actual);
    }
}
