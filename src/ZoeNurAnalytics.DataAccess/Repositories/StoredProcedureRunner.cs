using System.Data;
using System.Data.Common;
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

    private async Task<T> ExecuteAsync<T>(
        Func<DbConnection, CommandDefinition, Task<T>> query,
        string procedureName,
        DynamicParameters parameters,
        CancellationToken cancellationToken)
    {
        var command = new CommandDefinition(
            procedureName,
            parameters,
            commandType: CommandType.StoredProcedure,
            commandTimeout: _commandTimeoutSeconds,
            cancellationToken: cancellationToken);

        // Her çağrıda yeni bağlantı; açık bağlantı saklanmaz, havuzlamayı ADO.NET yapar.
        await using var connection = _connectionFactory.CreateConnection();

        // 1) Bağlantı aşaması: buradaki her SQL/havuz hatası "veri kaynağı yok" demektir (API: 503).
        try
        {
            await connection.OpenAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException && !cancellationToken.IsCancellationRequested)
        {
            throw new DataSourceUnavailableException(ex);
        }

        // 2) Sorgu aşaması.
        try
        {
            return await query(connection, command);
        }
        catch (SqlException ex) when (StoredProcedureValidationException.IsValidationNumber(ex.Number))
        {
            throw new StoredProcedureValidationException(ex.Number, ex);
        }
        catch (SqlException ex) when (cancellationToken.IsCancellationRequested)
        {
            // SqlClient iptali "Operation cancelled by user" SqlException'ı olarak bildirebilir; tek tipe indirgenir.
            throw new OperationCanceledException("Sorgu iptal edildi.", ex, cancellationToken);
        }
        catch (SqlException ex) when (ex.Number == DataSourceTimeoutException.SqlClientTimeoutNumber)
        {
            // Komut zaman aşımı (API: 504). Diğer sorgu hataları sınıflanmaz → beklenmeyen hata (API: 500).
            throw new DataSourceTimeoutException(_commandTimeoutSeconds, ex);
        }
    }
}
