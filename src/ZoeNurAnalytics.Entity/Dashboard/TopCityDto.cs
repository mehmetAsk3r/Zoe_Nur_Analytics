namespace ZoeNurAnalytics.Entity.Dashboard;

/// <summary>
/// İlk 10 teslimat ili — <c>dbo.usp_GetTopCities</c> sonuç kolonlarıyla aynı ad ve sırada.
/// İl = sipariş anındaki teslimat ili. Sıralama SQL'de: Revenue DESC, CityId.
/// </summary>
public sealed record TopCityDto(
    byte CityId,             // tinyint — plaka kodu
    string CityName,         // nvarchar(50)
    decimal Revenue,         // decimal(38,2) — R1, durum 4/5 hariç
    int OrderCount,          // int — ciroya giren sipariş
    decimal RevenueSharePct); // decimal(5,2) — aralığın toplam cirosu içindeki pay (81 il)
