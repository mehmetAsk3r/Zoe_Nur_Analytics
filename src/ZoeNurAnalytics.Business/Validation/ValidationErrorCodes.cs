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
    public const string InvalidCity = "InvalidCity";            // F4: yalnız uygulamada · F8 Order Explorer: SQL 50725
    public const string InvalidSort = "InvalidSort";            // SQL 50720 — beyaz liste dışı sıralama kolonu/yönü
    public const string InvalidAmount = "InvalidAmount";        // SQL 50721 — negatif, sınır dışı, 2'den fazla ondalık ya da min > max
    public const string InvalidSearch = "InvalidSearch";        // SQL 50722 — uzunluk ya da izin verilmeyen karakter
    public const string InvalidOrderId = "InvalidOrderId";      // SQL 50723
    public const string InvalidExportLimit = "InvalidExportLimit"; // SQL 50724 — yalnız sözleşme kayması (uygulama sabit 10.000 gönderir)
}
