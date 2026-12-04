using System.Reflection;
using Xunit;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Common;

namespace ZoeNurAnalytics.Tests.Architecture;

/// <summary>
/// Derlenmiş derlemelerin gerçekten kullandığı kütüphaneler (LayerDependencyTests proje referanslarına bakar;
/// bu test kodun içine sızan bağımlılıkları yakalar).
/// </summary>
public class AssemblyDependencyTests
{
    private static string[] ReferencedAssemblies(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).ToArray();

    [Fact]
    public void Business_HasNoHttpMvcOrSqlDependency()
    {
        var references = ReferencedAssemblies(typeof(DashboardService).Assembly);

        Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.DoesNotContain("Dapper", references);
        Assert.DoesNotContain("Microsoft.Data.SqlClient", references);
    }

    [Fact]
    public void DataAccess_HasNoHttpOrMvcDependency()
    {
        var references = ReferencedAssemblies(typeof(DashboardRepository).Assembly);

        Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.Contains("Dapper", references);
    }

    [Fact]
    public void Entity_ReferencesOnlyTheRuntime()
    {
        var references = ReferencedAssemblies(typeof(DateRangeRequest).Assembly);

        Assert.All(references, r => Assert.True(r == "netstandard" || r.StartsWith("System", StringComparison.Ordinal), r));
    }

    [Fact]
    public void Api_HasNoDapperOrSqlDependency()
    {
        var references = ReferencedAssemblies(typeof(ZoeNurAnalytics.API.Controllers.DashboardController).Assembly);

        Assert.DoesNotContain("Dapper", references);
        Assert.DoesNotContain("Microsoft.Data.SqlClient", references);
    }

    [Fact]
    public void AnalyticsControllers_DependOnlyOnBusinessServiceInterfaces()
    {
        var controllers = typeof(ZoeNurAnalytics.API.Controllers.DashboardController).Assembly.GetTypes()
            .Where(t => t.Name.EndsWith("Controller", StringComparison.Ordinal) && t.Name != "SystemController")
            .ToList();

        Assert.Equal(3, controllers.Count);
        foreach (var controller in controllers)
        {
            var parameters = controller.GetConstructors().Single().GetParameters();
            Assert.All(parameters, p =>
            {
                Assert.True(p.ParameterType.IsInterface, $"{controller.Name}: {p.ParameterType.Name}");
                Assert.Equal("ZoeNurAnalytics.Business.Services", p.ParameterType.Namespace);
            });
        }
    }

    [Fact]
    public void Api_ExposesOnlyGetEndpoints()
    {
        var actions = typeof(ZoeNurAnalytics.API.Controllers.DashboardController).Assembly.GetTypes()
            .Where(t => t.Name.EndsWith("Controller", StringComparison.Ordinal))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .ToList();

        Assert.NotEmpty(actions);
        Assert.All(actions, a => Assert.True(
            a.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpGetAttribute), false).Length == 1,
            $"{a.DeclaringType!.Name}.{a.Name} GET değil"));
    }

    [Fact]
    public void WebUI_HasNoSqlDapperBusinessOrDataAccessDependency()
    {
        // F7: Genel Bakış canlı veriyi YALNIZ REST API'den alır (Typed HttpClient); WebUI veritabanına bağlanamaz.
        var references = ReferencedAssemblies(typeof(ZoeNurAnalytics.WebUI.Services.Dashboard.DashboardPageService).Assembly);

        Assert.DoesNotContain("Dapper", references);
        Assert.DoesNotContain("Microsoft.Data.SqlClient", references);
        Assert.DoesNotContain("System.Data.SqlClient", references);
        Assert.DoesNotContain("ZoeNurAnalytics.Business", references);
        Assert.DoesNotContain("ZoeNurAnalytics.DataAccess", references);
        Assert.Contains("ZoeNurAnalytics.Entity", references);
    }

    [Fact]
    public void NoLayer_UsesEntityFramework()
    {
        var assemblies = new[] { typeof(DateRangeRequest).Assembly, typeof(DashboardRepository).Assembly, typeof(DashboardService).Assembly };

        Assert.All(assemblies, a => Assert.DoesNotContain(ReferencedAssemblies(a),
            r => r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)));
    }
}
