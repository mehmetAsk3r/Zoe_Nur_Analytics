using ZoeNurAnalytics.Entity.Common;

namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// Order Explorer'ın filtre alanları — liste, özet ve CSV dışa aktarma AYNI filtreyi kullanır
/// (SQL tarafında tek tanım: <c>dbo.ufn_FilterOrders</c>). Tarih zorunlu, diğer bütün filtreler isteğe bağlı;
/// verilen filtreler birlikte (VE) uygulanır.
/// </summary>
public class OrderExploreFilter : DateRangeRequest
{
    /// <summary>Teslimat ili (plaka kodu 1–81). Boş = bütün iller.</summary>
    /// <example>34</example>
    public byte? CityId { get; init; }

    /// <summary>Sipariş durumu: 1 Hazırlanıyor · 2 Kargoda · 3 Teslim Edildi · 4 İptal · 5 İade. Boş = bütün durumlar.</summary>
    /// <example>3</example>
    public OrderStatus? Status { get; init; }

    /// <summary>
    /// Arama metni (2–100 karakter). Türü metnin kendisinden anlaşılır:
    /// <c>ZN-</c> ile başlarsa sipariş numarası öneki, <c>CUST-</c> ile başlarsa müşteri numarası öneki
    /// (yalnız harf, rakam ve tire), aksi hâlde müşteri adında "içerir" araması. Boş = arama yok.
    /// </summary>
    /// <example>ZN-2025-07452</example>
    public string? Search { get; init; }

    /// <summary>En düşük sipariş tutarı (TotalAmount, dahil, ₺). Boş = alt sınır yok.</summary>
    /// <example>1000</example>
    public decimal? MinAmount { get; init; }

    /// <summary>En yüksek sipariş tutarı (TotalAmount, dahil, ₺). Boş = üst sınır yok.</summary>
    /// <example>5000</example>
    public decimal? MaxAmount { get; init; }

    /// <summary>Sıralama kolonu: <c>date</c> · <c>amount</c> · <c>orderNo</c> · <c>customer</c>. Varsayılan <c>date</c>.</summary>
    /// <example>date</example>
    public OrderSortField SortBy { get; init; } = OrderSortField.Date;

    /// <summary>Sıralama yönü: <c>asc</c> · <c>desc</c>. Varsayılan <c>desc</c> (en yeni / en yüksek önce).</summary>
    /// <example>desc</example>
    public SortDirection SortDir { get; init; } = SortDirection.Desc;
}
