using ZoeNurAnalytics.WebUI.Models.Components;

namespace ZoeNurAnalytics.WebUI.Models.ViewModels;

/// <summary>
/// F6 sayfa iskeleti (Sales Intelligence; Order Explorer F8'de canlı veriye bağlandı → Models/Orders). Başlık, ikon, renk ve bölüm adları onaylı Stitch
/// ekranlarından (S-B) alınır. HİÇBİR SAYI YOKTUR: analitik bileşenler <see cref="ComponentState.Pending"/> durumundadır
/// ve hangi fazda bağlanacaklarını söyler (F9 Sales Intelligence). Sahte veri yok (D71).
/// Genel Bakış F7'de canlı veriye bağlandı: Models/Dashboard/DashboardViewModelFactory.cs.
/// Tasarımdaki "CANLI VERİ AKIŞI", "Son güncelleme: 5 dk önce", "2.450.000+" gibi ifadeler bilerek alınmadı.
/// </summary>
public static class PageSkeletons
{
    private static KpiCardModel Kpi(string title, string icon, KpiAccent accent, StateMessageModel message) =>
        new(title, icon, accent) { State = ComponentState.Pending, StateMessage = message };
}
