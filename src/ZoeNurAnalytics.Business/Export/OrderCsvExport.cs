using Microsoft.Extensions.Logging;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Business.Export;

/// <summary>
/// Hazırlanmış bir CSV dışa aktarma: SQL çalışmış, girdi reddi/bağlantı/zaman aşımı hataları ÇOKTAN görülmüştür
/// (ilk satır okundu). Çağıran (API) bu nesneyi aldıktan SONRA yanıt başlıklarını yazar; böylece hatalar hâlâ 400/503/504 olur.
/// Satırlar SQL okuyucusundan doğrudan çıkış akışına yazılır, belleğe toplanmaz (en fazla <see cref="ValidationLimits.MaxExportRows"/>).
/// Mutlaka <see cref="DisposeAsync"/> ile bırakılmalıdır (SQL bağlantısını kapatır).
/// </summary>
public sealed class OrderCsvExport : IAsyncDisposable
{
    /// <summary>Bu kadar satırda bir yazıcı boşaltılır: istemci indirmeyi hemen görür, bellek sabit kalır.</summary>
    private const int FlushEveryRows = 500;

    private readonly IAsyncEnumerator<OrderExportRowDto> _rows;
    private readonly ILogger _logger;
    private bool _hasCurrent;
    private bool _written;

    internal OrderCsvExport(IAsyncEnumerator<OrderExportRowDto> rows, bool hasFirstRow, string fileName, ILogger logger)
    {
        _rows = rows;
        _hasCurrent = hasFirstRow;
        FileName = fileName;
        _logger = logger;
    }

    public string FileName { get; }

    public string ContentType => OrderCsvFormat.ContentType;

    /// <summary>Satır sınırı (yanıt başlığında bildirilir; arayüz toplam bu sınırı aşıyorsa uyarır).</summary>
    public int RowLimit => ValidationLimits.MaxExportRows;

    /// <summary>
    /// BOM + başlık + satırlar. Döndürülen değer yazılan veri satırı sayısıdır (başlık hariç).
    /// Yazma sırasında oluşan veri katmanı hatası iş katmanı tipine çevrilip fırlatılır; yanıt başladığı için
    /// çağıran bağlantıyı yarıda keser (istemci eksik dosya görür, sahte "tamamlandı" yok).
    /// </summary>
    public async Task<int> WriteToAsync(Stream output, CancellationToken cancellationToken)
    {
        if (_written)
        {
            throw new InvalidOperationException("CSV yalnız bir kez yazılabilir.");
        }

        _written = true;
        var count = 0;
        await using var writer = new StreamWriter(output, OrderCsvFormat.Encoding, bufferSize: 16 * 1024, leaveOpen: true)
        {
            NewLine = OrderCsvFormat.NewLine,
        };

        await writer.WriteLineAsync(OrderCsvFormat.HeaderLine().AsMemory(), cancellationToken);
        while (_hasCurrent)
        {
            await writer.WriteLineAsync(OrderCsvFormat.Line(_rows.Current).AsMemory(), cancellationToken);
            count++;
            if (count % FlushEveryRows == 0)
            {
                await writer.FlushAsync(cancellationToken);
            }

            _hasCurrent = await StoredProcedureErrorTranslator.RunAsync(
                () => _rows.MoveNextAsync().AsTask(), _logger, nameof(WriteToAsync));
        }

        await writer.FlushAsync(cancellationToken);
        return count;
    }

    public ValueTask DisposeAsync() => _rows.DisposeAsync();
}
