namespace VehicleApi.DTOs;

public record VehicleResponse(
    string Id, string DealershipId, string Brand, string Model, int Year, string Code, bool IsAvailable);
