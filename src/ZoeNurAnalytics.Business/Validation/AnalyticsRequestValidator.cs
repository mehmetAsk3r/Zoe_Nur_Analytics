using System.Globalization;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Business.Validation;

internal readonly record struct ValidDateRange(DateOnly StartDate, DateOnly EndDate);

internal readonly record struct ValidOrderSearch(
    DateOnly StartDate, DateOnly EndDate, byte CityId, OrderStatus Status, int PageNumber, int PageSize);

/// <summary>
/// İstekleri veritabanına gitmeden doğrular; bütün hataları birlikte toplar (kullanıcı tek seferde görür).
/// Geçerse SP'nin istediği null olmayan değerleri döndürür.
/// </summary>
internal static class AnalyticsRequestValidator
{
    // Mesajlar Türkçe; sayı biçimi makinenin kültürüne bağlı kalmasın (1.100, 100.000).
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static ValidDateRange ValidateDateRange(DateRangeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var failures = new List<ValidationFailure>();
        var range = CheckDateRange(request, failures);
        ThrowIfAny(failures);
        return range!.Value;
    }

    public static ValidOrderSearch ValidateOrderSearch(OrderSearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var failures = new List<ValidationFailure>();
        var range = CheckDateRange(request, failures);

        if (request.CityId is null)
        {
            failures.Add(new(nameof(request.CityId), ValidationErrorCodes.FilterRequired, "İl seçilmelidir."));
        }
        else if (request.CityId is < ValidationLimits.MinCityId or > ValidationLimits.MaxCityId)
        {
            failures.Add(new(nameof(request.CityId), ValidationErrorCodes.InvalidCity,
                $"İl kodu {ValidationLimits.MinCityId}–{ValidationLimits.MaxCityId} arasında olmalıdır."));
        }

        if (request.Status is null)
        {
            failures.Add(new(nameof(request.Status), ValidationErrorCodes.FilterRequired, "Sipariş durumu seçilmelidir."));
        }
        else if (!Enum.IsDefined(request.Status.Value))
        {
            failures.Add(new(nameof(request.Status), ValidationErrorCodes.InvalidStatus, "Sipariş durumu geçersiz."));
        }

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
        return new ValidOrderSearch(
            range!.Value.StartDate, range.Value.EndDate, request.CityId!.Value, request.Status!.Value,
            request.PageNumber, request.PageSize);
    }

    /// <summary>F9 (S6): iki dönem ayrı ayrı, aynı kurallarla; bütün hatalar birlikte döner.</summary>
    public static (ValidDateRange Current, ValidDateRange Comparison) ValidatePeriodComparison(PeriodComparisonRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var failures = new List<ValidationFailure>();
        var current = CheckDateRange(request, failures);
        var comparison = CheckDateRange(request.CompareStartDate, request.CompareEndDate,
            nameof(request.CompareStartDate), nameof(request.CompareEndDate), "Karşılaştırma dönemi: ", failures);
        ThrowIfAny(failures);
        return (current!.Value, comparison!.Value);
    }

    internal static ValidDateRange? CheckDateRange(DateRangeRequest request, List<ValidationFailure> failures) =>
        CheckDateRange(request.StartDate, request.EndDate, nameof(request.StartDate), nameof(request.EndDate), "", failures);

    private static ValidDateRange? CheckDateRange(
        DateOnly? startDate, DateOnly? endDate, string startField, string endField, string prefix, List<ValidationFailure> failures)
    {
        if (startDate is null)
        {
            failures.Add(new(startField, ValidationErrorCodes.DateRequired, prefix + "Başlangıç tarihi zorunludur."));
        }

        if (endDate is null)
        {
            failures.Add(new(endField, ValidationErrorCodes.DateRequired, prefix + "Bitiş tarihi zorunludur."));
        }

        if (startDate is not { } start || endDate is not { } end)
        {
            return null;
        }

        if (start > end)
        {
            failures.Add(new(endField, ValidationErrorCodes.DateOrder,
                prefix + "Bitiş tarihi başlangıç tarihinden önce olamaz."));
            return null;
        }

        // SQL ile aynı ölçü: DATEDIFF(day, start, end) = gün numarası farkı.
        if (end.DayNumber - start.DayNumber > ValidationLimits.MaxRangeDays)
        {
            failures.Add(new(endField, ValidationErrorCodes.DateRangeTooLong,
                prefix + string.Format(Turkish, "Tarih aralığı en fazla {0:N0} gün olabilir.", ValidationLimits.MaxRangeDays)));
            return null;
        }

        return new ValidDateRange(start, end);
    }

    private static void ThrowIfAny(List<ValidationFailure> failures)
    {
        if (failures.Count > 0)
        {
            throw new RequestValidationException(failures);
        }
    }
}
