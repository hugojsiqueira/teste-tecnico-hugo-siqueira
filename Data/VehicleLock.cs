using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Oracle.ManagedDataAccess.Client;

namespace VehicleApi.Data;

// Todos os caminhos que alteram disponibilidade/agenda do veículo adquirem
// o mesmo lock Oracle na transação, inclusive em réplicas diferentes da API.
public static class VehicleLock
{
    public static async Task<bool> AcquireAsync(AppDbContext context, string id, CancellationToken ct)
    {
        var transaction = context.Database.CurrentTransaction
            ?? throw new InvalidOperationException("VehicleLock requer uma transação ativa.");

        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = "SELECT \"Id\" FROM \"Vehicles\" WHERE \"Id\" = :vehicleId FOR UPDATE";
        command.Parameters.Add(new OracleParameter { ParameterName = "vehicleId", OracleDbType = OracleDbType.Varchar2, Value = id });
        return await command.ExecuteScalarAsync(ct) is not null;
    }
}
