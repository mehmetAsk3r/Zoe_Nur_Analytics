namespace ZoeNurAnalytics.DataAccess.Repositories;

/// <summary>
/// SQL satırından DTO'ya geçişte beklenmeyen veriyi SESSİZCE düzeltmez:
/// NULL olmaması gereken bir kolon NULL gelirse ya da enum dışı bir kod gelirse açık hata verir.
/// Hata mesajı yalnız kolon adını içerir (veri değeri ya da bağlantı bilgisi yok).
/// </summary>
internal static class RowValue
{
    public static T Required<T>(T? value, string column) where T : struct =>
        value ?? throw new InvalidDataException($"Beklenmeyen NULL değer: {column}.");

    public static TEnum ToEnum<TEnum>(byte value, string column) where TEnum : struct, Enum
    {
        var result = (TEnum)Enum.ToObject(typeof(TEnum), value);
        return Enum.IsDefined(result)
            ? result
            : throw new InvalidDataException($"Tanımsız kod: {column}.");
    }
}
