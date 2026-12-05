using ZoeNurAnalytics.WebUI.Models.Components;

namespace ZoeNurAnalytics.WebUI.Models.ViewModels;

// Genel Bakış (F7) modeli: Models/Dashboard/DashboardViewModels.cs · Sipariş Yönetimi (F8): Models/Orders/OrdersViewModels.cs.

/// <summary>Satış Analitiği (F6 iskeleti; nihai ekran F9).</summary>
public sealed record SalesIntelligencePageViewModel(
    PageHeaderModel Header,
    FilterBarModel Filter,
    IReadOnlyList<KpiCardModel> Kpis,
    ChartContainerModel PeriodComparison,
    TableContainerModel TopCategories);
