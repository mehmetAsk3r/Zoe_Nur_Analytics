namespace ZoeNurAnalytics.Business.Validation;

/// <summary>
/// Uygulamanın doğrulama kodları. SQL karşılığı olanlar 05_procedures.sql'deki THROW kodlarıyla eşlenir (D57).
/// </summary>
public static class ValidationErrorCodes
{
    public const string DateRequired = "DateRequired";          // SQL 50701
    public const string DateOrder = "DateOrder";                // SQL 50702
    public const string DateRangeTooLong = "DateRangeTooLong";  // SQL 50703
    public const string FilterRequired = "FilterRequired";      // SQL 50704
    public const string InvalidStatus = "InvalidStatus";        // SQL 50705
    public const string InvalidPageSize = "InvalidPageSize";    // SQL 50706
    public const string InvalidPageNumber = "InvalidPageNumber";// SQL 50707
    public const string InvalidCity = "InvalidCity";            // yalnız uygulamada (SP bilinmeyen ilde boş sonuç döner)
}
