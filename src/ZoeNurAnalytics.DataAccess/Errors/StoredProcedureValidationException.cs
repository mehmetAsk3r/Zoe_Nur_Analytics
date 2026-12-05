namespace ZoeNurAnalytics.DataAccess.Errors;

/// <summary>
/// Stored procedure'ün kendi girdi doğrulaması (THROW 50701–50707 · F8: 50720–50725) bir parametreyi reddetti.
/// SqlException bu tipe çevrilir; üst katman SQL istemcisinin tiplerini bilmek zorunda kalmaz.
/// Business önce doğruladığı için bu istisnanın görülmesi "sözleşme kayması" demektir.
/// </summary>
public sealed class StoredProcedureValidationException : Exception
{
    /// <summary>F4 sözleşmesindeki kodlar (05_procedures.sql, D51).</summary>
    public const int DateRequired = 50701;
    public const int DateOrder = 50702;
    public const int DateRangeTooLong = 50703;
    public const int FilterRequired = 50704;
    public const int InvalidStatus = 50705;
    public const int InvalidPageSize = 50706;
    public const int InvalidPageNumber = 50707;

    /// <summary>F8 Order Explorer kodları (10_order_explorer_procedures.sql).</summary>
    public const int InvalidSort = 50720;
    public const int InvalidAmountRange = 50721;
    public const int InvalidSearch = 50722;
    public const int InvalidOrderId = 50723;
    public const int InvalidExportLimit = 50724;
    public const int InvalidCity = 50725;

    public StoredProcedureValidationException(int sqlErrorNumber, Exception innerException)
        : base($"Stored procedure girdi doğrulaması reddetti (SQL hata kodu {sqlErrorNumber}).", innerException)
    {
        SqlErrorNumber = sqlErrorNumber;
    }

    public int SqlErrorNumber { get; }

    public static bool IsValidationNumber(int number) =>
        number is >= DateRequired and <= InvalidPageNumber or >= InvalidSort and <= InvalidCity;
}
