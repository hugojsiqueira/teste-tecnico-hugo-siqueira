namespace VehicleApi.Entities;

public class Vehicle
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string DealershipId { get; set; } = "";
    public Dealership Dealership { get; set; } = null!;
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int Year { get; set; }
    public string Code { get; set; } = "";
    public bool IsAvailable { get; set; } = true;
}
