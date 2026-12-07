using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace ZoeNurAnalytics.Tests.DataAccess;

/// <summary>
/// F6.2 · Veritabanı betiklerinin onaylanan performans kararlarıyla tutarlılığı (diskteki dosyalar; veritabanı gerekmez).
/// TD15: OPTION (OPTIMIZE FOR UNKNOWN) yalnız Q01/Q03/Q04'te; Q02 değişmez; 50701–50707 korunur.
/// TD16: temiz kurulum AUTO_CLOSE'u yalnız uygulama veritabanında kapatır.
/// İddialar yorumları çıkarılmış KODU ölçer (yorumdaki bir açıklama testi geçirmez/kırmaz).
/// </summary>
public class DatabaseScriptTests
{
    private const string Hint = "OPTION (OPTIMIZE FOR UNKNOWN)";

    private static string RepoFile(params string[] path)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ZoeNurAnalytics.sln")))
        {
            dir = dir.Parent;
        }
        var root = dir?.FullName ?? throw new InvalidOperationException("ZoeNurAnalytics.sln bulunamadı.");
        return File.ReadAllText(Path.Combine([root, .. path]), Encoding.UTF8);
    }

    /// <summary>Blok (/* */) ve satır (--) yorumlarını atar; dizgi içindeki '--' bu betiklerde yok.</summary>
    internal static string Code(string sql) =>
        Regex.Replace(Regex.Replace(sql, @"/\*.*?\*/", " ", RegexOptions.Singleline), @"--[^\r\n]*", " ");

    private static int Count(string text, string value) => Regex.Matches(text, Regex.Escape(value), RegexOptions.IgnoreCase).Count;

    /// <summary>05_procedures.sql → prosedür adı → o prosedürün kodu (yorumsuz).</summary>
    private static Dictionary<string, string> Procedures()
    {
        var code = Code(RepoFile("database", "05_procedures.sql"));
        var parts = Regex.Split(code, @"CREATE\s+OR\s+ALTER\s+PROCEDURE\s+dbo\.", RegexOptions.IgnoreCase).Skip(1);
        return parts.ToDictionary(p => Regex.Match(p, @"^\w+").Value, p => p.Split("\nGO", 2)[0]);
    }

    [Theory]
    [InlineData("usp_GetDashboardKpis", 1)]
    [InlineData("usp_GetTopCategories", 1)]
    [InlineData("usp_GetRepeatCustomerRate", 1)]
    [InlineData("usp_SearchOrders", 0)]
    public void ProceduresScript_HasOptimizeForUnknown_OnlyOnDateRangeReports(string procedure, int expected)
    {
        var body = Procedures()[procedure];

        Assert.Equal(expected, Count(body, Hint));
        Assert.Equal(expected, Count(body, "OPTION ("));       // başka sorgu ipucu eklenmedi
        Assert.Equal(0, Count(body, "RECOMPILE"));
    }

    [Theory]
    [InlineData("usp_GetDashboardKpis", "50701,50702,50703")]
    [InlineData("usp_GetTopCategories", "50701,50702,50703")]
    [InlineData("usp_GetRepeatCustomerRate", "50701,50702,50703")]
    [InlineData("usp_SearchOrders", "50701,50702,50703,50704,50705,50706,50707")]
    public void ProceduresScript_KeepsValidationErrorCodes(string procedure, string codes)
    {
        var found = Regex.Matches(Procedures()[procedure], @"THROW\s+(\d+)").Select(m => m.Groups[1].Value);

        Assert.Equal(codes, string.Join(",", found));
    }

    [Fact]
    public void SchemaScript_TurnsAutoCloseOff_OnlyForApplicationDatabase_WithoutKillingSessions()
    {
        var code = Code(RepoFile("database", "01_schema.sql"));
        var block = Regex.Match(code, @"IF\s+N'\$\(DatabaseName\)'\s*=\s*N'ZoeNurAnalyticsDb'.*?SET\s+AUTO_CLOSE\s+OFF\s*;", RegexOptions.Singleline);

        Assert.True(block.Success, "01_schema.sql: AUTO_CLOSE OFF yalnız ZoeNurAnalyticsDb koşuluyla bulunamadı.");
        Assert.Equal(1, Count(code, "AUTO_CLOSE OFF"));
        Assert.Equal(0, Count(code, "ROLLBACK IMMEDIATE"));
        Assert.Equal(0, Count(code, "AUTO_CLOSE ON"));
    }

    /// <summary>
    /// F8.2-A · D108 kapısı (50713) hiçbir nesne oluşturulmadan ÖNCE çalışır ve hata betiği durdurur → başarısız
    /// kurulumda mevcut fonksiyon, prosedürler ve izinler korunur. Çalışma anı kanıtı: database/tests/10_d108_gate_failure_test.sql.
    /// </summary>
    [Fact]
    public void OrderExplorerScript_ChecksD108Invariant_BeforeAnyObjectIsCreatedOrGranted()
    {
        var code = Code(RepoFile("database", "10_order_explorer_procedures.sql"));

        var stopOnError = code.IndexOf(":on error exit", StringComparison.Ordinal);
        var gate = code.IndexOf("THROW 50713", StringComparison.Ordinal);
        var firstObject = Regex.Match(code, @"CREATE\s+OR\s+ALTER\s+(FUNCTION|PROCEDURE)", RegexOptions.IgnoreCase).Index;
        var firstGrant = code.IndexOf("GRANT ", StringComparison.OrdinalIgnoreCase);

        Assert.Equal(1, Count(code, "THROW 50713"));                       // tek kapı, sonda ikinci denetim yok
        Assert.True(stopOnError >= 0 && stopOnError < gate, ":on error exit kapıdan önce olmalı.");
        Assert.True(gate < firstObject, "D108 kapısı ilk CREATE OR ALTER'dan önce olmalı.");
        Assert.True(gate < firstGrant, "D108 kapısı izinlerden önce olmalı.");
        Assert.Matches(@"LAG\(o\.OrderDate\)\s+OVER\s+\(ORDER\s+BY\s+o\.OrderId\)", code[..firstObject]);
        // Test kancası yalnız ters sıra sayısına EKLENİR (gerçek ihlali gizleyemez) ve oturuma özeldir.
        Assert.Matches(@"\+\s*ISNULL\(TRY_CONVERT\(int,\s*SESSION_CONTEXT\(N'zn\.d108\.simulate'\)\),\s*0\)", code);
    }

    [Fact]
    public void D108GateFailureTest_SimulatesViolation_WithoutWritingData()
    {
        var code = Code(RepoFile("database", "tests", "10_d108_gate_failure_test.sql"));

        Assert.Contains(":on error exit", code);
        Assert.Matches(@"sp_set_session_context\s+@key\s*=\s*N'zn\.d108\.simulate',\s*@value\s*=\s*1", code);
        Assert.Contains(@":r database\10_order_explorer_procedures.sql", code);
        Assert.DoesNotMatch(@"\b(INSERT|UPDATE|DELETE|MERGE|TRUNCATE|DROP|ALTER)\b", code);
    }

    /// <summary>
    /// F9-A · 11_sales_intelligence_procedures.sql: iki yeni prosedür, mevcutların kurallarıyla (TD15 ipucu, 50701–50703,
    /// R1 ciro filtresi), dinamik SQL / şema / indeks değişikliği yok, izin yalnız raporlama rolüne ve yalnız EXECUTE.
    /// </summary>
    [Fact]
    public void SalesIntelligenceScript_AddsTwoReadOnlyProcedures_UnderTheSameRules()
    {
        var code = Code(RepoFile("database", "11_sales_intelligence_procedures.sql"));
        var parts = Regex.Split(code, @"CREATE\s+OR\s+ALTER\s+PROCEDURE\s+dbo\.", RegexOptions.IgnoreCase).Skip(1)
            .ToDictionary(p => Regex.Match(p, @"^\w+").Value, p => p.Split("\nGO", 2)[0]);

        Assert.Equal(["usp_GetTopCustomers", "usp_GetCategoryMonthlySales"], parts.Keys);
        foreach (var body in parts.Values)
        {
            Assert.Equal(1, Count(body, Hint));
            foreach (var code5070x in new[] { "THROW 50701", "THROW 50702", "THROW 50703" })
            {
                Assert.Equal(1, Count(body, code5070x));
            }
            Assert.Matches(@"o\.Status\s+NOT\s+IN\s+\(4,\s*5\)", body);              // R1: iptal ve iade ciroya girmez
            Assert.Contains("DATEADD(day, 1, @EndDate)", body);                       // bitiş günü dahil
        }
        Assert.Contains("TOP (20)", parts["usp_GetTopCustomers"]);
        Assert.Matches(@"CategoryRank\s*<=\s*5", parts["usp_GetCategoryMonthlySales"]);

        var noStrings = Regex.Replace(code, @"N?'[^']*'", "''");                     // PRINT/THROW metinleri kod değildir
        Assert.DoesNotMatch(@"(?i)\b(sp_executesql|EXEC\s*\(|EXECUTE\s*\(|CREATE\s+(UNIQUE\s+)?(NONCLUSTERED\s+|CLUSTERED\s+)?INDEX|ALTER\s+TABLE|UPDATE|DELETE|MERGE|TRUNCATE)\b", noStrings);
        Assert.DoesNotMatch(@"(?i)\bINSERT\s+(INTO\s+)?(?!@)", noStrings);          // yalnız öz-testin tablo değişkeni (@R)
        var grants = Regex.Matches(code, @"GRANT\s+(\w+)\s+ON\s+OBJECT::dbo\.(\w+)\s+TO\s+(\w+)", RegexOptions.IgnoreCase);
        Assert.Equal(2, grants.Count);
        Assert.All(grants, g => { Assert.Equal("EXECUTE", g.Groups[1].Value); Assert.Equal("app_salespulse_reader", g.Groups[3].Value); });
        Assert.True(code.IndexOf(":on error exit", StringComparison.Ordinal) < code.IndexOf("CREATE OR ALTER", StringComparison.Ordinal));
    }

    [Fact]
    public void ProductUnitsScript_AddsIndependentReadOnlyRanking_WithoutChangingRevenueRules()
    {
        var code = Code(RepoFile("database", "12_top_products_by_units.sql"));
        var body = Regex.Split(code, @"CREATE\s+OR\s+ALTER\s+PROCEDURE\s+dbo\.", RegexOptions.IgnoreCase)
            .Skip(1).Single(p => p.StartsWith("usp_GetTopProductsByUnits", StringComparison.Ordinal))
            .Split("\nGO", 2)[0];

        Assert.Equal(1, Count(body, "OPTION (OPTIMIZE FOR UNKNOWN)"));
        Assert.Equal(1, Count(body, "THROW 50701"));
        Assert.Equal(1, Count(body, "THROW 50702"));
        Assert.Equal(1, Count(body, "THROW 50703"));
        Assert.Contains("o.Status NOT IN (4, 5)", body);
        Assert.Contains("DATEADD(day, 1, @EndDate)", body);
        Assert.Contains("ORDER BY x.UnitsSold DESC, x.ProductId", body);
        Assert.Contains("SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2)))", body);
        Assert.Contains("TOP (10)", body);

        var noStrings = Regex.Replace(code, @"N?'[^']*'", "''");
        Assert.DoesNotMatch(@"(?i)\b(sp_executesql|EXEC\s*\(|EXECUTE\s*\(|CREATE\s+(UNIQUE\s+)?(NONCLUSTERED\s+|CLUSTERED\s+)?INDEX|ALTER\s+TABLE|UPDATE|DELETE|MERGE|TRUNCATE)\b", noStrings);
        Assert.DoesNotMatch(@"(?i)\bINSERT\s+(INTO\s+)?(?!@)", noStrings);
        var grants = Regex.Matches(code, @"GRANT\s+(\w+)\s+ON\s+OBJECT::dbo\.(\w+)\s+TO\s+(\w+)", RegexOptions.IgnoreCase);
        Assert.Single(grants);
        Assert.Equal("EXECUTE", grants[0].Groups[1].Value);
        Assert.Equal("usp_GetTopProductsByUnits", grants[0].Groups[2].Value);
        Assert.Equal("app_salespulse_reader", grants[0].Groups[3].Value);
    }

    [Fact]
    public void RollbackScript_HoldsFourPreChangeDefinitions_WithoutTheHint()
    {
        var script = RepoFile("database", "rollback", "F62_rollback_procedures.sql");

        Assert.Equal(4, Regex.Matches(script, @"INSERT @Backup \(Name, Sha, Def\) VALUES \(N'usp_\w+', '[0-9A-F]{64}', N'").Count);
        Assert.Equal(0, Count(script, "OPTIMIZE FOR UNKNOWN"));   // F6.2 ÖNCESİ tanımlar
        Assert.Contains("THROW 50795", script);                   // onaysız çalışmaz
    }
}
