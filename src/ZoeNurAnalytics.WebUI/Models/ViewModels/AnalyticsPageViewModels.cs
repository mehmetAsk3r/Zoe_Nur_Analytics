using ZoeNurAnalytics.WebUI.Models.Components;

namespace ZoeNurAnalytics.WebUI.Models.ViewModels;

// Genel Bakış (F7) modeli: Models/Dashboard/DashboardViewModels.cs (DashboardPageViewModel).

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
