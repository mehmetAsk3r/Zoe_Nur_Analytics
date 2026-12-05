using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using ZoeNurAnalytics.DataAccess.Connection;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Options;

namespace ZoeNurAnalytics.DataAccess.Repositories;

/// <summary>
/// Üç repository'nin ortak bağlantı/komut kalıbı. Generic repository DEĞİLDİR:
/// SQL ve eşleme her repository'de kalır; burada yalnız bağlantının açılıp kapanması,
/// CommandDefinition (StoredProcedure + timeout + CancellationToken) ve hata çevirisi vardır.
/// </summary>
public sealed class StoredProcedureRunner
{
    private readonly ISqlConnectionFactory _connectionFactory;
    private readonly int _commandTimeoutSeconds;

    public StoredProcedureRunner(ISqlConnectionFactory connectionFactory, IOptions<DataAccessOptions> options)
    {
        _connectionFactory = connectionFactory;
        _commandTimeoutSeconds = options.Value.CommandTimeoutSeconds;
    }

    /// <summary>Tek satır döndüren prosedür (toplamlar; boş aralıkta da tam 1 satır döner).</summary>
    public Task<TRow> QuerySingleAsync<TRow>(string procedureName, DynamicParameters parameters, CancellationToken cancellationToken) =>
        ExecuteAsync(
            (connection, command) => connection.QuerySingleAsync<TRow>(command),
            procedureName, parameters, cancellationToken);

    /// <summary>Çok satır döndüren prosedür. Satır sayısı SQL'de sınırlıdır (TOP 10 / tek sayfa).</summary>
    public async Task<IReadOnlyList<TRow>> QueryAsync<TRow>(string procedureName, DynamicParameters parameters, CancellationToken cancellationToken) =>
        (await ExecuteAsync(
            (connection, command) => connection.QueryAsync<TRow>(command),
            procedureName, parameters, cancellationToken)).AsList();

    /// <summary>
    /// SP tarihleri <c>date</c>'tir; değer gün başlangıcı olarak ve açık <see cref="DbType.Date"/> ile bağlanır
    /// (örtük dönüşüm yok, saat kısmı SQL'e hiç gitmez).
    /// </summary>
    public static DynamicParameters DateRange(DateOnly startDate, DateOnly endDate)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@StartDate", startDate.ToDateTime(TimeOnly.MinValue), DbType.Date, ParameterDirection.Input);
        parameters.Add("@EndDate", endDate.ToDateTime(TimeOnly.MinValue), DbType.Date, ParameterDirection.Input);
        return parameters;
    }

    /// <summary>
    /// Birden çok sonuç kümesi döndüren prosedür (sipariş başlığı + kalemleri). <paramref name="read"/> bağlantı açıkken
    /// çalışır ve kümeleri sırayla okur; dönüş değeri tamamen belleğe alınmış olmalıdır (tek siparişin kalemleri — sınırlı).
    /// </summary>
    public Task<T> QueryMultipleAsync<T>(
        string procedureName,
        DynamicParameters parameters,
        Func<SqlMapper.GridReader, Task<T>> read,
        CancellationToken cancellationToken) =>
        ExecuteAsync(
            async (connection, command) =>
            {
                await using var grid = await connection.QueryMultipleAsync(command);
                return await read(grid);
            },
            procedureName, parameters, cancellationToken);

    /// <summary>
    /// Satırları belleğe TOPLAMADAN tek tek akıtır (CSV dışa aktarma). Bağlantı ve okuyucu, numaralandırma bitene ya da
    /// numaralandırıcı bırakılana kadar açık kalır. Hatalar diğer yöntemlerle AYNI tiplere çevrilir; SP'nin girdi reddi
    /// ilk <c>MoveNextAsync</c>'te görülür (çağıran yanıtı yazmaya başlamadan önce ilk satırı okuyarak 400/503/504'ü yakalar).
    /// Satır eşlemesi Dapper'ın kolon ADI ile eşleyen ayrıştırıcısıyla, okuyucu başına bir kez kurulur.
    /// </summary>
    public async IAsyncEnumerable<TRow> StreamAsync<TRow>(
        string procedureName,
        DynamicParameters parameters,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var command = Command(procedureName, parameters, cancellationToken);

        await using var connection = _connectionFactory.CreateConnection();
        await OpenAsync(connection, cancellationToken);

        DbDataReader reader;
        try
        {
            reader = await connection.ExecuteReaderAsync(command, CommandBehavior.SingleResult);
        }
        catch (SqlException ex) when (Translate(ex, cancellationToken) is { } translated)
        {
            throw translated;
        }

        await using (reader)
        {
            var parse = reader.GetRowParser<TRow>();
            while (true)
            {
                bool hasRow;
                try
                {
                    hasRow = await reader.ReadAsync(cancellationToken);
                }
                catch (SqlException ex) when (Translate(ex, cancellationToken) is { } translated)
                {
                    throw translated;
                }

                if (!hasRow)
                {
                    yield break;
                }

                yield return parse(reader);
            }
        }
    }

    private CommandDefinition Command(string procedureName, DynamicParameters parameters, CancellationToken cancellationToken) =>
        new(
            procedureName,
            parameters,
            commandType: CommandType.StoredProcedure,
            commandTimeout: _commandTimeoutSeconds,
            cancellationToken: cancellationToken);

    private async Task<T> ExecuteAsync<T>(
        Func<DbConnection, CommandDefinition, Task<T>> query,
        string procedureName,
        DynamicParameters parameters,
        CancellationToken cancellationToken)
    {
        var command = Command(procedureName, parameters, cancellationToken);

        // Her çağrıda yeni bağlantı; açık bağlantı saklanmaz, havuzlamayı ADO.NET yapar.
        await using var connection = _connectionFactory.CreateConnection();
        await OpenAsync(connection, cancellationToken);

        // 2) Sorgu aşaması.
        try
        {
            return await query(connection, command);
        }
        catch (SqlException ex) when (Translate(ex, cancellationToken) is { } translated)
        {
            throw translated;
        }
    }

    /// <summary>1) Bağlantı aşaması: buradaki her SQL/havuz hatası "veri kaynağı yok" demektir (API: 503).</summary>
    private static async Task OpenAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        try
        {
            await connection.OpenAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException && !cancellationToken.IsCancellationRequested)
        {
            throw new DataSourceUnavailableException(ex);
        }
    }

    /// <summary>
    /// Sorgu aşamasındaki SqlException'ın sınıflanması; <c>null</c> → sınıflanmaz, olduğu gibi geçer (API: 500).
    /// </summary>
    private Exception? Translate(SqlException ex, CancellationToken cancellationToken)
    {
        if (StoredProcedureValidationException.IsValidationNumber(ex.Number))
        {
            return new StoredProcedureValidationException(ex.Number, ex);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            // SqlClient iptali "Operation cancelled by user" SqlException'ı olarak bildirebilir; tek tipe indirgenir.
            return new OperationCanceledException("Sorgu iptal edildi.", ex, cancellationToken);
        }

        if (ex.Number == DataSourceTimeoutException.SqlClientTimeoutNumber)
        {
            // Komut zaman aşımı (API: 504). Diğer sorgu hataları sınıflanmaz → beklenmeyen hata (API: 500).
            return new DataSourceTimeoutException(_commandTimeoutSeconds, ex);
        }

        return null;
    }
}
