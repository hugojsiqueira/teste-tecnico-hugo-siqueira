using System.ComponentModel.DataAnnotations;

namespace VehicleApi.DTOs;

public class VehicleRequest
{
    [Required]
    public required Guid DealershipId { get; init; }

    [Required, StringLength(80, MinimumLength = 2)]
    public required string Brand { get; init; }

    [Required, StringLength(100, MinimumLength = 1)]
    public required string Model { get; init; }

    [Range(1886, 2100)]
    public required int Year { get; init; }

    [Required, StringLength(30, MinimumLength = 1)]
    public required string Code { get; init; }

    public required bool IsAvailable { get; init; }
}
