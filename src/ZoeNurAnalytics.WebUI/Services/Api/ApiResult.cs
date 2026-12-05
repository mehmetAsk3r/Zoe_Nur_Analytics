namespace ZoeNurAnalytics.WebUI.Services.Api;

/// <summary>Bir API çağrısının sonucu. Ekran her durumu ayrı gösterir; "veri yok" ile "veri alınamadı" karışmaz.</summary>
public enum ApiResultStatus
{
    /// <summary>200 ve gövde okundu.</summary>
    Success,
    /// <summary>400: istek parametreleri reddedildi (ör. tarih aralığı).</summary>
    BadRequest,
    /// <summary>API'ye ulaşılamadı ya da API veri kaynağına ulaşamadı (503).</summary>
    Unavailable,
    /// <summary>HttpClient zaman aşımı ya da API'nin sorgu zaman aşımı (504).</summary>
    Timeout,
    /// <summary>500, beklenmeyen kod ya da okunamayan gövde.</summary>
    Error,
    /// <summary>404: istenen kayıt yok (F8 sipariş detayı).</summary>
    NotFound,
    /// <summary>429: istek sınırı aşıldı (F8 CSV dışa aktarma, S10).</summary>
    TooManyRequests,
}

/// <summary>Durum + değer (yalnız <see cref="ApiResultStatus.Success"/>'te) + kullanıcıya gösterilebilecek kısa mesaj.</summary>
public sealed record ApiResult<T>(ApiResultStatus Status, T? Value, string? Message = null)
{
    public bool IsSuccess => Status == ApiResultStatus.Success && Value is not null;

    public static ApiResult<T> Ok(T value) => new(ApiResultStatus.Success, value);

    public static ApiResult<T> Fail(ApiResultStatus status, string message) => new(status, default, message);

    /// <summary>Aynı başarısızlığı başka bir tipe taşır (ör. kapsam alınamadıysa bağımlı bölümler).</summary>
    public ApiResult<TOther> As<TOther>() => new(Status, default, Message);
}
