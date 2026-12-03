using ZoeNurAnalytics.WebUI.Models.Components;

namespace ZoeNurAnalytics.WebUI.Models.ViewModels;

/// <summary>
/// F6 sayfa iskeletleri. Başlık, ikon, renk ve bölüm adları onaylı Stitch ekranlarından (D-B, S-B) alınır.
/// HİÇBİR SAYI YOKTUR: analitik bileşenler <see cref="ComponentState.Pending"/> durumundadır ve hangi fazda
/// bağlanacaklarını söyler (F7 Dashboard · F8 Order Explorer · F9 Sales Intelligence). Sahte veri yok (D71).
/// Tasarımdaki "CANLI VERİ AKIŞI", "Son güncelleme: 5 dk önce", "2.450.000+" gibi ifadeler bilerek alınmadı.
/// </summary>
public static class PageSkeletons
{
    public const string DashboardPhase = "F7";
    public const string OrdersPhase = "F8";
    public const string SalesIntelligencePhase = "F9";

    public static DashboardPageViewModel Dashboard()
    {
        var pending = StateMessages.Pending(DashboardPhase);
        return new DashboardPageViewModel(
            new PageHeaderModel("Genel Bakış", "analytics", "Sentetik e-ticaret sipariş verisinin konsolide özeti.")
            {
                Badge = ComponentStyles.Pending(DashboardPhase),
                GlobalFilterPhase = DashboardPhase,
            },
            [
                Kpi("Toplam Sipariş", "shopping_cart", KpiAccent.Blue, pending),
                Kpi("Toplam Ciro", "payments", KpiAccent.Lavender, pending),
                Kpi("Toplam Müşteri", "group", KpiAccent.Mint, pending),
                Kpi("Ortalama Sepet Tutarı (AOV)", "shopping_bag", KpiAccent.Orange, pending),
            ],
            new ChartContainerModel("dashboard-trend", "Aylık Ciro ve Sipariş Hacmi Trendi (Son 12 Ay)", "Aylık ciro ve sipariş adedi, çift eksen")
            {
                StateMessage = pending,
                Legend =
                [
                    new("Ciro (₺ Milyon)", "w-3.5 h-3 rounded bg-gradient-to-t from-[#93B4F5] to-[#C4B5FD]"),
                    new("Sipariş Hacmi (Bin Adet)", "w-3.5 h-1.5 rounded-full bg-[#10B981]"),
                ],
            },
            new TableContainerModel("Gelire Göre İlk 10 Kategori", "İptal ve iade hariç ciro",
                [new("#", "text-center w-10"), new("Kategori"), new("Ciro", "text-right"), new("Satış Adedi", "text-right"), new("Sipariş", "text-right")])
            {
                StateMessage = pending,
            });
    }

    public static OrderExplorerPageViewModel Orders()
    {
        var pending = StateMessages.Pending(OrdersPhase);
        return new OrderExplorerPageViewModel(
            new PageHeaderModel("Sipariş Yönetimi", "receipt_long", "Siparişlerin sunucu tarafında filtrelenmesi ve sayfalanması.")
            {
                Badge = ComponentStyles.Pending(OrdersPhase),
            },
            new FilterBarModel("Sipariş Filtreleri",
            [
                new("Sipariş No / Müşteri", "search", "Sipariş no veya müşteri adı"),
                new("Tarih Aralığı", "calendar_month", "Tarih aralığı seçin"),
                new("Teslimat İli", "location_on", "İl seçin (81 il)", "text-secondary"),
                new("Sipariş Durumu", "local_shipping", "Durum seçin", "text-tertiary"),
            ])
            {
                PendingBadge = ComponentStyles.Pending(OrdersPhase),
                Note = "Filtreler F8 aşamasında API'ye bağlanacak.",
            },
            new TableContainerModel("Siparişler", "Sıralama: sipariş tarihi (yeniden eskiye)",
                [
                    new("Sipariş No"), new("Müşteri"), new("İl"), new("Tarih"),
                    new("Tutar", "text-right"), new("Ödeme"), new("Durum", "text-center"),
                ])
            {
                StateMessage = pending,
                Pagination = new PaginationModel(1, 50, 0) { IsEnabled = false },
            });
    }

    public static SalesIntelligencePageViewModel SalesIntelligence()
    {
        var pending = StateMessages.Pending(SalesIntelligencePhase);
        return new SalesIntelligencePageViewModel(
            new PageHeaderModel("Satış Analitiği", "insights", "Dönem karşılaştırmalı satış, kategori ve müşteri analizleri.")
            {
                Badge = ComponentStyles.Pending(SalesIntelligencePhase),
            },
            // S-B "Analiz Parametreleri & Filtreler" — alan adları ve ikon renkleri tasarımdaki gibi.
            new FilterBarModel("Analiz Parametreleri & Filtreler",
            [
                new("Ana Dönem (Cari)", "calendar_month", "Tarih aralığı seçin"),
                new("Karşılaştırma Dönemi (Önceki Yıl)", "history_toggle_off", "Karşılaştırma dönemi seçin", "text-tertiary"),
                new("Bölge / İl Filtresi", "location_on", "Tüm İller (81 İl)", "text-secondary"),
                new("Kategori Segmenti", "category", "Tüm Kategoriler", "text-on-surface-variant"),
            ])
            {
                Presets = ["YTD (Yılbaşından Bugüne)", "Son 30 Gün", "Son Çeyrek"],
                PendingBadge = ComponentStyles.Pending(SalesIntelligencePhase),
                Note = "Filtreler F9 aşamasında API'ye bağlanacak.",
            },
            [
                Kpi("Toplam Ciro", "payments", KpiAccent.Blue, pending),
                Kpi("Sipariş Sayısı", "receipt_long", KpiAccent.Lavender, pending),
                Kpi("Tekrar Alışveriş Oranı", "autorenew", KpiAccent.Mint, pending),
                Kpi("Müşteri Başına Ortalama Ciro", "person", KpiAccent.Orange, pending),
            ],
            new ChartContainerModel("sales-period-comparison", "Dönemsel Satış Karşılaştırması", "Cari dönem ile önceki dönemin aylık ciro dağılımı")
            {
                StateMessage = pending,
            },
            new TableContainerModel("Gelire Göre İlk 10 Kategori", "Seçili dönemde iptal ve iade hariç ciro",
                [new("#", "text-center w-10"), new("Kategori"), new("Ciro", "text-right"), new("Satış Adedi", "text-right"), new("Sipariş", "text-right")])
            {
                StateMessage = pending,
            });
    }

    private static KpiCardModel Kpi(string title, string icon, KpiAccent accent, StateMessageModel message) =>
        new(title, icon, accent) { State = ComponentState.Pending, StateMessage = message };
}
