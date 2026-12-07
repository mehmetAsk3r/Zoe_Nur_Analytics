using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Business.Services;

/// <summary>
/// S3 · Kategorilerin aylık performansı (D118): SQL'in döndürdüğü TOPLANMIŞ satırları (ilk 5 kategori × verili aylar,
/// en fazla 5 × 37) çoklu çizgi grafiğinin biçimine çevirir. Toplama, sıralama ve ilk 5 seçimi SQL'dedir; burada yalnız
/// yerleştirme yapılır (ham sipariş satırı yok, GroupBy yok).
/// </summary>
public static class CategoryTrendBuilder
{
    /// <summary>SP sözleşmesi: <c>CategoryRank &lt;= 5</c>.</summary>
    public const int CategoryLimit = 5;

    public static CategoryTrendDto Build(DateOnly startDate, DateOnly endDate, IReadOnlyList<CategoryMonthlySalesDto> rows)
    {
        // Ay ekseni: en az bir kategorinin satışı olan aylar, takvim sırasıyla. Verisiz ay eklenmez (uydurma yok).
        var monthKeys = new SortedSet<int>();
        foreach (var row in rows)
        {
            monthKeys.Add(MonthKey(row.Year, row.Month));
        }
        var monthIndex = new Dictionary<int, int>();
        var months = new List<CategoryTrendMonthDto>(monthKeys.Count);
        foreach (var key in monthKeys)
        {
            var (year, month) = (key / 100, key % 100);
            var monthStart = new DateOnly(year, month, 1);
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            monthIndex[key] = months.Count;
            months.Add(new CategoryTrendMonthDto(year, month, IsPartialMonth: monthStart < startDate || monthEnd > endDate));
        }

        // Seriler SQL'in sırasıyla (CategoryRank); o ayda satışı olmayan kategori gerçekten 0'dır (ay başka kategoride verili).
        var series = new List<(CategoryMonthlySalesDto Head, decimal[] Revenue, int[] Units)>();
        var byCategory = new Dictionary<short, int>();
        foreach (var row in rows)
        {
            if (!byCategory.TryGetValue(row.CategoryId, out var index))
            {
                index = series.Count;
                byCategory[row.CategoryId] = index;
                series.Add((row, new decimal[months.Count], new int[months.Count]));
            }
            var slot = monthIndex[MonthKey(row.Year, row.Month)];
            series[index].Revenue[slot] = row.Revenue;
            series[index].Units[slot] = row.UnitsSold;
        }

        if (series.Count > CategoryLimit)
        {
            throw new InvalidDataException("İlk 5 kategori sözleşmesinden fazla kategori döndü.");
        }

        return new CategoryTrendDto(
            startDate,
            endDate,
            months,
            series.Select(s => new CategorySeriesDto(
                    s.Head.CategoryId, s.Head.CategoryName, s.Head.CategoryRank, s.Head.CategoryRevenue, s.Head.CategoryRevenueSharePct,
                    s.Revenue, s.Units))
                .ToList());
    }

    private static int MonthKey(int year, int month) => year * 100 + month;
}
