namespace ZoeNurAnalytics.Entity.Common;

/// <summary>
/// Raporların ortak tarih filtresi. Her iki uç da DAHİLDİR:
/// SQL tarafında <c>OrderDate &gt;= StartDate AND OrderDate &lt; EndDate + 1 gün</c> olarak uygulanır,
/// yani EndDate gününün tamamı (23:59:59 dahil) sonuca girer.
/// Alanlar nullable'dır: "gönderilmedi" ile geçerli bir tarih ayırt edilebilsin (doğrulama Business'ta).
/// </summary>
public class DateRangeRequest
{
    /// <summary>Başlangıç tarihi (dahil), yyyy-MM-dd. Zorunlu.</summary>
    /// <example>2025-01-01</example>
    public DateOnly? StartDate { get; init; }

    /// <summary>Bitiş tarihi (dahil — günün tamamı), yyyy-MM-dd. Zorunlu; başlangıçtan önce olamaz; aralık en fazla 1.100 gün.</summary>
    /// <example>2025-12-31</example>
    public DateOnly? EndDate { get; init; }
}
