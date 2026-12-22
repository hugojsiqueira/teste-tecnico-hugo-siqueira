using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;
using VehicleApi.Data;
using VehicleApi.DTOs;
using VehicleApi.Entities;
using VehicleApi.Exceptions;
using VehicleApi.Interfaces;

namespace VehicleApi.Services;

public class VehicleService(AppDbContext context) : IVehicleService
{
    private static VehicleResponse Map(Vehicle v) =>
        new(v.Id, v.DealershipId, v.Brand, v.Model, v.Year, v.Code, v.IsAvailable);

    public async Task<List<VehicleResponse>> GetAllAsync(Guid? dealershipId, bool? available, CancellationToken ct)
    {
        var query = context.Vehicles.AsNoTracking();
        if (dealershipId is Guid dealer)
            query = query.Where(v => v.DealershipId == dealer.ToString());
        if (available is bool flag)
            query = query.Where(v => v.IsAvailable == flag);
        return await query.OrderBy(v => v.Brand).ThenBy(v => v.Model)
            .Select(v => new VehicleResponse(v.Id, v.DealershipId, v.Brand, v.Model, v.Year, v.Code, v.IsAvailable))
            .ToListAsync(ct);
    }

    public async Task<VehicleResponse?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var vehicle = await context.Vehicles.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id.ToString(), ct);
        return vehicle is null ? null : Map(vehicle);
    }

    public async Task<VehicleResponse> CreateAsync(VehicleRequest request, CancellationToken ct)
    {
        if (!await context.Dealerships.AnyAsync(d => d.Id == request.DealershipId.ToString(), ct))
            throw ApiException.NotFound("dealership_not_found", "Concessionária não encontrada.");

        var vehicle = new Vehicle { DealershipId = request.DealershipId.ToString() };
        Apply(vehicle, request);
        context.Vehicles.Add(vehicle);
        await SaveAsync(ct);
        return Map(vehicle);
    }

    public async Task<VehicleResponse> UpdateAsync(Guid id, VehicleRequest request, CancellationToken ct)
    {
        await using var tx = await context.Database.BeginTransactionAsync(ct);
        if (!await VehicleLock.AcquireAsync(context, id.ToString(), ct))
            throw ApiException.NotFound("vehicle_not_found", "Veículo não encontrado.");

        var vehicle = await context.Vehicles.SingleAsync(v => v.Id == id.ToString(), ct);
        if (vehicle.DealershipId != request.DealershipId.ToString())
            throw ApiException.BadRequest("vehicle_dealership_immutable", "Não é permitido transferir veículo de unidade.");
        Apply(vehicle, request);
        await SaveAsync(ct);
        await tx.CommitAsync(ct);
        return Map(vehicle);
    }

    private static void Apply(Vehicle vehicle, VehicleRequest request)
    {
        var brand = request.Brand.Trim();
        var model = request.Model.Trim();
        var code = request.Code.Trim().ToUpperInvariant();
        if (brand.Length < 2 || model.Length == 0 || code.Length == 0)
            throw ApiException.BadRequest("invalid_vehicle", "Preencha a marca, modelo e código do veículo.");
        vehicle.Brand = brand;
        vehicle.Model = model;
        vehicle.Year = request.Year;
        vehicle.Code = code;
        vehicle.IsAvailable = request.IsAvailable;
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await context.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is OracleException { Number: 1 })
        {
            throw ApiException.Conflict("duplicate_vehicle_code", "Já existe um veículo com esse código na unidade.");
        }
    }
}
