namespace ZoeNurAnalytics.Entity.Common;

/// <summary>
/// Raporların ortak tarih filtresi. Her iki uç da DAHİLDİR:
/// SQL tarafında <c>OrderDate &gt;= StartDate AND OrderDate &lt; EndDate + 1 gün</c> olarak uygulanır,
/// yani EndDate gününün tamamı (23:59:59 dahil) sonuca girer.
/// Alanlar nullable'dır: "gönderilmedi" ile geçerli bir tarih ayırt edilebilsin (doğrulama Business'ta).
/// </summary>
public class DateRangeRequest
{
    public DateOnly? StartDate { get; init; }

    public DateOnly? EndDate { get; init; }
}
