using ZoeNurAnalytics.WebUI.Models.Components;

namespace ZoeNurAnalytics.WebUI.Models.ViewModels;

/// <summary>Genel Bakış (F6 iskeleti). KPI ve grafikler F7'de API'ye bağlanır; şimdi "Henüz bağlanmadı" gösterir.</summary>
public sealed record DashboardPageViewModel(
    PageHeaderModel Header,
    IReadOnlyList<KpiCardModel> Kpis,
    ChartContainerModel Trend,
    TableContainerModel TopCategories);

/// <summary>Sipariş Yönetimi / Order Explorer (F6 iskeleti; nihai ekran F8).</summary>
public sealed record OrderExplorerPageViewModel(
    PageHeaderModel Header,
    FilterBarModel Filter,
    TableContainerModel Orders);

/// <summary>Satış Analitiği (F6 iskeleti; nihai ekran F9).</summary>
public sealed record SalesIntelligencePageViewModel(
    PageHeaderModel Header,
    FilterBarModel Filter,
    IReadOnlyList<KpiCardModel> Kpis,
    ChartContainerModel PeriodComparison,
    TableContainerModel TopCategories);
