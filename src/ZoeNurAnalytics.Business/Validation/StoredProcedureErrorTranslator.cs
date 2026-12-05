using Microsoft.Extensions.Logging;
using ZoeNurAnalytics.Business.Errors;
using ZoeNurAnalytics.DataAccess.Errors;

namespace ZoeNurAnalytics.Business.Validation;

/// <summary>
/// SQL 50701–50707 ve 50720–50725 (F8) → uygulama doğrulama hatası (D57).
/// Business önce doğruladığı için buraya düşmek "C# ve SP sınırları ayrıştı" demektir:
/// kullanıcıya aynı 400 cevabı döner, ayrıca UYARI loglanır ki sözleşme kayması fark edilsin.
/// </summary>
internal static class StoredProcedureErrorTranslator
{
    public static ValidationFailure Map(int sqlErrorNumber) => sqlErrorNumber switch
    {
        StoredProcedureValidationException.DateRequired =>
            new("DateRange", ValidationErrorCodes.DateRequired, "Başlangıç ve bitiş tarihi zorunludur."),
        StoredProcedureValidationException.DateOrder =>
            new("DateRange", ValidationErrorCodes.DateOrder, "Bitiş tarihi başlangıç tarihinden önce olamaz."),
        StoredProcedureValidationException.DateRangeTooLong =>
            new("DateRange", ValidationErrorCodes.DateRangeTooLong, "Tarih aralığı çok uzun."),
        StoredProcedureValidationException.FilterRequired =>
            new("Filter", ValidationErrorCodes.FilterRequired, "İl ve sipariş durumu seçilmelidir."),
        StoredProcedureValidationException.InvalidStatus =>
            new("Status", ValidationErrorCodes.InvalidStatus, "Sipariş durumu geçersiz."),
        StoredProcedureValidationException.InvalidPageSize =>
            new("PageSize", ValidationErrorCodes.InvalidPageSize, "Sayfa boyutu yalnız 25, 50 veya 100 olabilir."),
        StoredProcedureValidationException.InvalidPageNumber =>
            new("PageNumber", ValidationErrorCodes.InvalidPageNumber, "Sayfa numarası geçersiz."),
        StoredProcedureValidationException.InvalidSort =>
            new("SortBy", ValidationErrorCodes.InvalidSort, "Sıralama kolonu veya yönü geçersiz."),
        StoredProcedureValidationException.InvalidAmountRange =>
            new("Amount", ValidationErrorCodes.InvalidAmount, "Tutar aralığı geçersiz."),
        StoredProcedureValidationException.InvalidSearch =>
            new("Search", ValidationErrorCodes.InvalidSearch, "Arama metni geçersiz."),
        StoredProcedureValidationException.InvalidOrderId =>
            new("OrderId", ValidationErrorCodes.InvalidOrderId, "Sipariş kimliği geçersiz."),
        StoredProcedureValidationException.InvalidExportLimit =>
            new("MaxRows", ValidationErrorCodes.InvalidExportLimit, "Dışa aktarma satır sınırı geçersiz."),
        StoredProcedureValidationException.InvalidCity =>
            new("CityId", ValidationErrorCodes.InvalidCity, "İl kodu geçersiz."),
        _ => throw new ArgumentOutOfRangeException(nameof(sqlErrorNumber), sqlErrorNumber, "Bilinmeyen SP doğrulama kodu."),
    };

    /// <summary>
    /// Repository çağrısını sarar ve veri katmanı hatalarını iş katmanı tiplerine çevirir; API yalnız bunları bilir:
    /// SP reddi → <see cref="RequestValidationException"/> · bağlantı yok → <see cref="AnalyticsUnavailableException"/> ·
    /// komut zaman aşımı → <see cref="AnalyticsTimeoutException"/>. İptal ve beklenmeyen hatalar olduğu gibi geçer.
    /// </summary>
    public static async Task<T> RunAsync<T>(Func<Task<T>> repositoryCall, ILogger logger, string operation)
    {
        try
        {
            return await repositoryCall();
        }
        catch (StoredProcedureValidationException ex)
        {
            logger.LogWarning(
                "Sözleşme kayması: {Operation} için Business doğrulamasından geçen girdi SP tarafından reddedildi (SQL {SqlErrorNumber}).",
                operation, ex.SqlErrorNumber);
            throw new RequestValidationException([Map(ex.SqlErrorNumber)]);
        }
        catch (DataSourceUnavailableException ex)
        {
            throw new AnalyticsUnavailableException(ex);
        }
        catch (DataSourceTimeoutException ex)
        {
            throw new AnalyticsTimeoutException(ex);
        }
    }
}
