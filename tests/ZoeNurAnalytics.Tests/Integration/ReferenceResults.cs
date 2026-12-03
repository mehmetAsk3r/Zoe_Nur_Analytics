using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// F3 başlangıç ölçümünün referans sonuçları (docs/perf/results, 06_after_measure.sql VERIFY).
/// Parametreler: 2025-01-01 … 2025-12-31, il 34, durum 3 (Teslim Edildi), sayfa boyutu 50.
///
/// Özetler SQL'deki biçimin birebir C# karşılığıyla hesaplanır:
/// <c>HASHBYTES('SHA2_256', STRING_AGG(CONCAT_WS('|', ...), N'¶'))</c> → nvarchar = UTF-16LE,
/// tarih <c>CONVERT(varchar(19), OrderDate, 126)</c>, ondalık sayılar kültürden bağımsız (nokta).
/// </summary>
internal static class ReferenceResults
{
    public static readonly DateOnly StartDate = new(2025, 1, 1);
    public static readonly DateOnly EndDate = new(2025, 12, 31);
    public const byte CityId = 34;
    public const OrderStatus Status = OrderStatus.Delivered;
    public const int PageSize = 50;

    public const string Kpis = "671898 | 7515908889.11 | 69837 | 597667 | 12575.41";
    public const string OrdersPage1Sha256 = "4607C3DA81C2186C07673B1130B0A10AEBC34C1C4A901C25E9D7FF80C00D643A";
    public const string OrdersPage1000Sha256 = "3F69CC33E4D4E9950E92353DADEBB11A6BB6B6389A7C09DA4727FAD29CD86638";
    public const string TopCategoriesSha256 = "31EF1ED56DD2EAAA72A03B6B439C5FE522193C0AFFBF5D06A72087D27F023B2D";
    public const string RepeatCustomerRate = "67406 | 46269 | 68.64";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Format(DashboardKpiDto k) =>
        string.Join(" | ", k.TotalOrders.ToString(Inv), k.Revenue.ToString(Inv), k.CustomerCount.ToString(Inv),
            k.RevenueOrders.ToString(Inv), k.AverageBasket?.ToString(Inv));

    public static string Format(RepeatCustomerRateDto r) =>
        string.Join(" | ", r.PurchasingCustomers.ToString(Inv), r.RepeatCustomers.ToString(Inv), r.RepeatRatePct?.ToString(Inv));

    public static string Hash(IEnumerable<OrderListItemDto> rows) => Sha256(rows.Select(o => string.Join("|",
        o.OrderId.ToString(Inv), o.OrderNo, o.CustomerName, o.CityName,
        o.OrderDate.ToString("yyyy-MM-dd'T'HH:mm:ss", Inv), o.TotalAmount.ToString(Inv),
        ((byte)o.PaymentMethod).ToString(Inv), ((byte)o.Status).ToString(Inv))));

    public static string Hash(IEnumerable<TopCategoryDto> rows) => Sha256(rows.Select(c => string.Join("|",
        c.CategoryId.ToString(Inv), c.CategoryName, c.Revenue.ToString(Inv), c.UnitsSold.ToString(Inv), c.OrderCount.ToString(Inv))));

    private static string Sha256(IEnumerable<string> rows) =>
        Convert.ToHexString(SHA256.HashData(Encoding.Unicode.GetBytes(string.Join("¶", rows))));
}
