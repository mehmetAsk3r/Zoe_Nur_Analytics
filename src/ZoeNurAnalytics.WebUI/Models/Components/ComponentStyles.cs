using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.WebUI.Models.Components;

/// <summary>Bileşenin veri durumu. F6'da analitik bileşenler <see cref="Empty"/> ya da <see cref="Pending"/> gösterir.</summary>
public enum ComponentState
{
    /// <summary>Veri geldi, gösteriliyor.</summary>
    Ready,
    /// <summary>Veri yükleniyor.</summary>
    Loading,
    /// <summary>Sorgu çalıştı, sonuç boş.</summary>
    Empty,
    /// <summary>Veri alınamadı (sunucu hatası, okunamayan yanıt ya da geçersiz filtre).</summary>
    Error,
    /// <summary>API'ye ya da API'nin veri kaynağına ulaşılamadı (bağlantı yok, 503).</summary>
    Unavailable,
    /// <summary>İstek ya da sorgu zamanında tamamlanmadı (HttpClient zaman aşımı, 504).</summary>
    Timeout,
    /// <summary>Özellik henüz uygulanmadı (ilgili faz yazılır). Çalışıyormuş gibi gösterilmez.</summary>
    Pending,
}

/// <summary>D-B KPI kartlarının dört pastel vurgu rengi.</summary>
public enum KpiAccent { Blue, Lavender, Mint, Orange }

/// <summary>Rozet tonları: tasarım rehberi "Durum Rozet Renkleri" + yardımcı tonlar.</summary>
public enum BadgeTone { Emerald, Blue, Indigo, Rose, Amber, Slate, Primary }

/// <summary>
/// Bileşen sınıf eşlemeleri. Kaynak: Stitch D-B (KPI kartları) ve Frontend Implementation Guide §2 (rozetler).
/// SINIF ADLARI TAM METİN olarak burada durur: Tailwind bu dosyayı tarar (tailwind.config.js → content).
/// Sınıf adını parça parça birleştirmek (ör. "bg-" + renk) derlenmiş CSS'ten silinmesine yol açar.
/// </summary>
public static class ComponentStyles
{
    public sealed record KpiAccentStyle(string Border, string TopBar, string IconBox, string ChangePill);

    public static KpiAccentStyle Kpi(KpiAccent accent) => accent switch
    {
        KpiAccent.Blue => new(
            "border-[#93B4F5]/40", "from-blue-400 to-indigo-500",
            "bg-[#EFF6FF] text-[#2563EB] border-[#93B4F5]/30", "bg-blue-50 text-blue-700 border-blue-200/60"),
        KpiAccent.Lavender => new(
            "border-[#C4B5FD]/40", "from-purple-400 to-violet-500",
            "bg-[#F5F3FF] text-[#7C3AED] border-[#C4B5FD]/30", "bg-purple-50 text-purple-700 border-purple-200/60"),
        KpiAccent.Mint => new(
            "border-[#A7DFC8]/50", "from-emerald-400 to-teal-500",
            "bg-[#ECFDF5] text-[#059669] border-[#A7DFC8]/40", "bg-emerald-50 text-emerald-700 border-emerald-200/60"),
        KpiAccent.Orange => new(
            "border-[#F8C69D]/50", "from-amber-400 to-orange-500",
            "bg-[#FFF7ED] text-[#D97706] border-[#F8C69D]/40", "bg-amber-50 text-amber-700 border-amber-200/60"),
        _ => throw new ArgumentOutOfRangeException(nameof(accent), accent, null),
    };

    public static string Badge(BadgeTone tone) => tone switch
    {
        BadgeTone.Emerald => "bg-emerald-50 text-emerald-700 border-emerald-200",
        BadgeTone.Blue => "bg-blue-50 text-blue-700 border-blue-200",
        BadgeTone.Indigo => "bg-indigo-50 text-indigo-700 border-indigo-200",
        BadgeTone.Rose => "bg-rose-50 text-rose-700 border-rose-200",
        BadgeTone.Amber => "bg-amber-50 text-amber-700 border-amber-200",
        BadgeTone.Slate => "bg-slate-100 text-slate-700 border-slate-200",
        BadgeTone.Primary => "bg-blue-100 text-blue-800 border-blue-200",
        _ => throw new ArgumentOutOfRangeException(nameof(tone), tone, null),
    };

    /// <summary>Sipariş durumu → rozet (rehber §2). Etiketler veritabanı tanımıyla aynı (database-schema.md).</summary>
    public static BadgeModel ForOrderStatus(OrderStatus status) => status switch
    {
        OrderStatus.Preparing => new("Hazırlanıyor", BadgeTone.Indigo),
        OrderStatus.Shipped => new("Kargoda", BadgeTone.Blue),
        OrderStatus.Delivered => new("Teslim Edildi", BadgeTone.Emerald),
        OrderStatus.Cancelled => new("İptal", BadgeTone.Rose),
        OrderStatus.Returned => new("İade", BadgeTone.Amber),
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    /// <summary>"Henüz uygulanmadı" rozeti: pasif öğeler hep aynı biçimde işaretlenir (AGENTS §6.6).</summary>
    public static BadgeModel Pending(string phase) => new("Yakında", BadgeTone.Amber, $"Bu özellik {phase} aşamasında etkinleşecek.");

    /// <summary>Kapsam dışı bırakılmış öğe (R10: Harita Detayı, PDF…) — "Yakında" değil, açıkça pasif.</summary>
    public static BadgeModel Passive(string reason) => new("Pasif", BadgeTone.Slate, reason);

    /// <summary>
    /// Sipariş durumu dağılımı (donut) renkleri — Stitch D-B "Accessible Harmonious Donut Chart":
    /// Teslim emerald-500 · Kargoda #3B82F6 · Hazırlanıyor #8B5CF6 · İptal #F43F5E · İade #F59E0B.
    /// Hex (grafik için) + lejant noktası sınıfı (TAM metin, Tailwind tarar).
    /// </summary>
    public static (string Hex, string DotClass, string Label) ForStatusChart(OrderStatus status) => status switch
    {
        OrderStatus.Delivered => ("#10B981", "bg-emerald-500 ring-emerald-100", "Teslim Edildi"),
        OrderStatus.Shipped => ("#3B82F6", "bg-[#3B82F6] ring-blue-100", "Kargoda / Yolda"),
        OrderStatus.Preparing => ("#8B5CF6", "bg-[#8B5CF6] ring-violet-100", "Hazırlanıyor"),
        OrderStatus.Cancelled => ("#F43F5E", "bg-[#F43F5E] ring-rose-100", "İptal Edildi"),
        OrderStatus.Returned => ("#F59E0B", "bg-[#F59E0B] ring-amber-100", "İade Edildi"),
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    /// <summary>Sıralı liste çubuk rengi — D-B "Gelire Göre İlk 10 Kategori"deki sıra renkleri birebir.</summary>
    public static string RankingBar(int rank) => rank switch
    {
        1 => "bg-gradient-to-r from-blue-500 to-indigo-500",
        2 => "bg-gradient-to-r from-purple-400 to-violet-500",
        3 => "bg-gradient-to-r from-emerald-400 to-teal-500",
        4 => "bg-gradient-to-r from-amber-400 to-orange-400",
        5 => "bg-[#93B4F5]",
        6 => "bg-[#C4B5FD]",
        7 => "bg-[#A7DFC8]",
        8 => "bg-[#F8C69D]",
        _ => "bg-slate-300",
    };

    /// <summary>İl kutucuğu: 1. il plakası dolu mavi + mavi pay, diğerleri açık (D-B "City 1" / "City 2…10").</summary>
    public static (string Plate, string Share) CityTile(bool isTop) => isTop
        ? ("bg-primary text-white shadow-sm", "bg-blue-100/70 text-primary")
        : ("bg-blue-100 text-primary", "bg-slate-200/70 text-slate-700");

    /// <summary>Donut lejantında yüzde rengi (D-B: "text-emerald-600 font-bold").</summary>
    public static string StatusShareText(OrderStatus status) => status switch
    {
        OrderStatus.Delivered => "text-emerald-700",
        OrderStatus.Shipped => "text-blue-700",
        OrderStatus.Preparing => "text-violet-700",
        OrderStatus.Cancelled => "text-rose-700",
        OrderStatus.Returned => "text-amber-700",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}

/// <summary>Durum ya da segment rozeti. <paramref name="Title"/> fare/ekran okuyucu açıklaması.</summary>
public sealed record BadgeModel(string Text, BadgeTone Tone, string? Title = null)
{
    public string CssClass => ComponentStyles.Badge(Tone);
}
