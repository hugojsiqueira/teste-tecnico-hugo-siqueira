namespace VehicleApi.Entities;

public enum AppointmentStatus { Scheduled, Cancelled }

public class Appointment
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string DealershipId { get; set; } = "";
    public Dealership Dealership { get; set; } = null!;
    public string VehicleId { get; set; } = "";
    public Vehicle Vehicle { get; set; } = null!;
    public string CustomerId { get; set; } = "";
    public Customer Customer { get; set; } = null!;
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public int DurationMinutes { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancellationReason { get; set; }
}
