using VehicleApi.DTOs;
using VehicleApi.Entities;

namespace VehicleApi.Interfaces;

public interface IAppointmentService
{
    Task<AppointmentResponse> CreateAsync(CreateAppointmentRequest request, CancellationToken ct);
    Task<List<AppointmentResponse>> ListAsync(Guid dealershipId, DateOnly? from, DateOnly? to, Guid? vehicleId, AppointmentStatus? status, CancellationToken ct);
    Task<AppointmentResponse> GetAsync(Guid id, CancellationToken ct);
    Task<AppointmentResponse> CancelAsync(Guid id, CancelAppointmentRequest request, CancellationToken ct);
}
