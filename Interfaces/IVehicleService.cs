using VehicleApi.DTOs;

namespace VehicleApi.Interfaces;

public interface IVehicleService
{
    Task<List<VehicleResponse>> GetAllAsync(Guid? dealershipId, bool? available, CancellationToken ct);
    Task<VehicleResponse?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<VehicleResponse> CreateAsync(VehicleRequest request, CancellationToken ct);
    Task<VehicleResponse> UpdateAsync(Guid id, VehicleRequest request, CancellationToken ct);
}
