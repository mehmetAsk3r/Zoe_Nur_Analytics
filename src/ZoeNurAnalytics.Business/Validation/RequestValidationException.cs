namespace ZoeNurAnalytics.Business.Validation;

/// <summary>
/// İstek parametreleri geçersiz. Veritabanına gidilmeden atılır (ya da SP'nin reddi buna çevrilir).
/// API katmanı (F5b) bunu 400 ProblemDetails'e çevirir; HTTP bilgisi burada yoktur.
/// </summary>
public sealed class RequestValidationException : Exception
{
    public RequestValidationException(IReadOnlyList<ValidationFailure> failures)
        : base("İstek parametreleri geçersiz.")
    {
        if (failures.Count == 0)
        {
            throw new ArgumentException("En az bir doğrulama hatası gerekir.", nameof(failures));
        }

        Failures = failures;
    }

    public IReadOnlyList<ValidationFailure> Failures { get; }
}
