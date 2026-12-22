using System.ComponentModel.DataAnnotations;
using VehicleApi.Entities;

namespace VehicleApi.DTOs;

public record DealershipResponse(
    string Id, string Name, string TimeZoneId, int OpensAtMinute, int ClosesAtMinute,
    int OpenDaysMask, int MinLeadMinutes, int MaxAdvanceDays, int PreparationMinutes,
    int MinCancelMinutes, int MinDurationMinutes, int MaxDurationMinutes);

public class CreateAppointmentRequest
{
    public required Guid DealershipId { get; init; }
    public required Guid VehicleId { get; init; }

    [Required, StringLength(150, MinimumLength = 2)]
    public required string CustomerName { get; init; }

    [StringLength(80)]
    public string? Phone { get; init; }

    [StringLength(254)]
    public string? Email { get; init; }

    // Horário local da concessionária, sem offset (ex.: 2026-12-23T10:00:00).
    public required DateTime StartLocal { get; init; }

    [Range(1, 1440)]
    public required int DurationMinutes { get; init; }
}

public class CancelAppointmentRequest
{
    [Required, StringLength(500, MinimumLength = 1)]
    public required string Reason { get; init; }
}

public record AppointmentResponse(
    string Id, string DealershipId, string VehicleId, string VehicleBrand, string VehicleModel,
    string VehicleCode, string CustomerId, string CustomerName, string? Phone, string? Email,
    DateTimeOffset StartAt, DateTimeOffset EndAt, int DurationMinutes, AppointmentStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset? CancelledAt, string? CancellationReason);
