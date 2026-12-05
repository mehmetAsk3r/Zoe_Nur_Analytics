using System.Globalization;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Business.Validation;

internal readonly record struct ValidOrderExplore(OrderExploreCriteria Criteria, int PageNumber, int PageSize);

/// <summary>
/// Order Explorer isteklerinin doğrulaması (F8). Bütün hatalar birlikte toplanır; geçerse SP'ye gidecek
/// normalize edilmiş ölçüt (<see cref="OrderExploreCriteria"/>) döner. Sınırlar SP ile aynıdır (50720–50725).
/// </summary>
internal static class OrderExploreValidator
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static ValidOrderExplore ValidateExplore(OrderExploreRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var failures = new List<ValidationFailure>();
        var criteria = CheckFilter(request, failures);

        if (request.PageNumber is < ValidationLimits.MinPageNumber or > ValidationLimits.MaxPageNumber)
        {
            failures.Add(new(nameof(request.PageNumber), ValidationErrorCodes.InvalidPageNumber,
                string.Format(Turkish, "Sayfa numarası {0}–{1:N0} arasında olmalıdır.", ValidationLimits.MinPageNumber, ValidationLimits.MaxPageNumber)));
        }

        if (!ValidationLimits.AllowedPageSizes.Contains(request.PageSize))
        {
            failures.Add(new(nameof(request.PageSize), ValidationErrorCodes.InvalidPageSize,
                "Sayfa boyutu yalnız 25, 50 veya 100 olabilir."));
        }

        ThrowIfAny(failures);
        return new ValidOrderExplore(criteria!, request.PageNumber, request.PageSize);
    }

    public static OrderExploreCriteria ValidateFilter(OrderExploreFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var failures = new List<ValidationFailure>();
        var criteria = CheckFilter(filter, failures);
        ThrowIfAny(failures);
        return criteria!;
    }

    public static void ValidateOrderId(int orderId)
    {
        if (orderId < ValidationLimits.MinOrderId)
        {
            throw new RequestValidationException(
                [new("OrderId", ValidationErrorCodes.InvalidOrderId, "Sipariş kimliği 1 veya daha büyük olmalıdır.")]);
        }
    }

    /// <summary>
    /// Arama metninin türü metnin kendisinden anlaşılır (kullanıcı ayrıca seçmez):
    /// <c>ZN-…</c> → sipariş numarası öneki · <c>CUST-…</c> → müşteri numarası öneki · diğer → müşteri adı "içerir".
    /// Numaralar büyük harfe çevrilir ve yalnız [A-Z0-9-] kabul eder; ad metni olduğu gibi (kontrol karakteri hariç) gider,
    /// LIKE kaçışı SQL'de yapılır.
    /// </summary>
    internal static (string? OrderNo, string? CustomerNo, string? CustomerName) ClassifySearch(string? search, List<ValidationFailure> failures)
    {
        var text = search?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return (null, null, null);
        }

        if (text.Length > ValidationLimits.MaxSearchLength || text.Any(char.IsControl))
        {
            failures.Add(new("Search", ValidationErrorCodes.InvalidSearch,
                $"Arama metni en fazla {ValidationLimits.MaxSearchLength} karakter olabilir ve kontrol karakteri içeremez."));
            return (null, null, null);
        }

        if (text.StartsWith(ValidationLimits.OrderNoPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var orderNo = text.ToUpperInvariant();
            return IsNumberPrefix(orderNo, ValidationLimits.MaxOrderNoLength)
                ? (orderNo, null, null)
                : Fail(failures, $"Sipariş numarası yalnız harf, rakam ve tire içerebilir (en fazla {ValidationLimits.MaxOrderNoLength} karakter, örn. ZN-2025-0745241).");
        }

        if (text.StartsWith(ValidationLimits.CustomerNoPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var customerNo = text.ToUpperInvariant();
            return IsNumberPrefix(customerNo, ValidationLimits.MaxCustomerNoLength)
                ? (null, customerNo, null)
                : Fail(failures, $"Müşteri numarası yalnız harf, rakam ve tire içerebilir (en fazla {ValidationLimits.MaxCustomerNoLength} karakter, örn. CUST-064666).");
        }

        return text.Length < ValidationLimits.MinSearchLength
            ? Fail(failures, $"Müşteri adı araması en az {ValidationLimits.MinSearchLength} karakter olmalıdır.")
            : (null, null, text);
    }

    private static OrderExploreCriteria? CheckFilter(OrderExploreFilter filter, List<ValidationFailure> failures)
    {
        var range = AnalyticsRequestValidator.CheckDateRange(filter, failures);

        if (filter.CityId is { } city && city is < ValidationLimits.MinCityId or > ValidationLimits.MaxCityId)
        {
            failures.Add(new(nameof(filter.CityId), ValidationErrorCodes.InvalidCity,
                $"İl kodu {ValidationLimits.MinCityId}–{ValidationLimits.MaxCityId} arasında olmalıdır."));
        }

        if (filter.Status is { } status && !Enum.IsDefined(status))
        {
            failures.Add(new(nameof(filter.Status), ValidationErrorCodes.InvalidStatus, "Sipariş durumu geçersiz."));
        }

        var (orderNo, customerNo, customerName) = ClassifySearch(filter.Search, failures);

        CheckAmount(filter.MinAmount, nameof(filter.MinAmount), failures);
        CheckAmount(filter.MaxAmount, nameof(filter.MaxAmount), failures);
        if (filter.MinAmount is { } min && filter.MaxAmount is { } max && min > max)
        {
            failures.Add(new(nameof(filter.MaxAmount), ValidationErrorCodes.InvalidAmount,
                "En yüksek tutar en düşük tutardan küçük olamaz."));
        }

        if (!Enum.IsDefined(filter.SortBy))
        {
            failures.Add(new(nameof(filter.SortBy), ValidationErrorCodes.InvalidSort,
                "Sıralama kolonu yalnız date, amount, orderNo veya customer olabilir."));
        }

        if (!Enum.IsDefined(filter.SortDir))
        {
            failures.Add(new(nameof(filter.SortDir), ValidationErrorCodes.InvalidSort, "Sıralama yönü yalnız asc veya desc olabilir."));
        }

        return range is { } r && failures.Count == 0
            ? new OrderExploreCriteria(
                r.StartDate, r.EndDate, filter.CityId, filter.Status, orderNo, customerNo, customerName,
                filter.MinAmount, filter.MaxAmount, filter.SortBy, filter.SortDir)
            : null;
    }

    private static void CheckAmount(decimal? amount, string field, List<ValidationFailure> failures)
    {
        if (amount is not { } value)
        {
            return;
        }

        // decimal(18,2): ikiden fazla ondalık sessizce yuvarlanmaz, reddedilir.
        if (value < 0 || value > ValidationLimits.MaxAmount || decimal.Round(value, 2) != value)
        {
            failures.Add(new(field, ValidationErrorCodes.InvalidAmount,
                string.Format(Turkish, "Tutar 0–{0:N0} ₺ arasında ve en fazla 2 ondalık basamaklı olmalıdır.", ValidationLimits.MaxAmount)));
        }
    }

    private static bool IsNumberPrefix(string value, int maxLength) =>
        value.Length >= ValidationLimits.MinNumberPrefixLength
        && value.Length <= maxLength
        && value.All(c => c is (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-');

    private static (string?, string?, string?) Fail(List<ValidationFailure> failures, string message)
    {
        failures.Add(new("Search", ValidationErrorCodes.InvalidSearch, message));
        return (null, null, null);
    }

    private static void ThrowIfAny(List<ValidationFailure> failures)
    {
        if (failures.Count > 0)
        {
            throw new RequestValidationException(failures);
        }
    }
}
