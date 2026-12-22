namespace VehicleApi.Entities;

public class Dealership
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "";
    public string TimeZoneId { get; set; } = "America/Belem";
    // Minutos desde a meia-noite; 540 = 09:00, 1080 = 18:00.
    public int OpensAtMinute { get; set; }
    public int ClosesAtMinute { get; set; }
    // Bit 0 = domingo, bit 1 = segunda, ... bit 6 = sábado.
    public int OpenDaysMask { get; set; }
    public int MinLeadMinutes { get; set; }
    public int MaxAdvanceDays { get; set; }
    public int PreparationMinutes { get; set; }
    public int MinCancelMinutes { get; set; }
    public int MinDurationMinutes { get; set; }
    public int MaxDurationMinutes { get; set; }
}
