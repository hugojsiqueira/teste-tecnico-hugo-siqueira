using VehicleApi.Entities;
using VehicleApi.Exceptions;
using VehicleApi.Services;

var dealer = new Dealership
{
    TimeZoneId = "America/Belem",
    OpensAtMinute = 540, ClosesAtMinute = 1080, OpenDaysMask = 126,
    MinLeadMinutes = 60, MaxAdvanceDays = 30, PreparationMinutes = 15,
    MinCancelMinutes = 120, MinDurationMinutes = 30, MaxDurationMinutes = 90
};
var now = new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero); // segunda, 09h em Belém
var startLocal = new DateTime(2026, 10, 5, 10, 0, 0);
var (start, end) = BookingRules.ValidateSchedule(dealer, startLocal, 30, now);
Check(start == now.UtcDateTime.AddHours(1), "antecedência no limite");
Check(end == start.AddMinutes(30), "duração");
Expect("minimum_notice", () => BookingRules.ValidateSchedule(dealer, startLocal.AddMinutes(-1), 30, now));
Expect("maximum_advance", () => BookingRules.ValidateSchedule(dealer, startLocal.AddDays(31), 30, now));
Expect("invalid_duration", () => BookingRules.ValidateSchedule(dealer, startLocal, 0, now));
Expect("invalid_duration", () => BookingRules.ValidateSchedule(dealer, startLocal, 91, now));
Expect("outside_business_hours", () => BookingRules.ValidateSchedule(dealer, startLocal.Date.AddDays(1).AddHours(17.75), 30, now));
Expect("outside_business_hours", () => BookingRules.ValidateSchedule(dealer, startLocal.AddDays(6), 30, now));
Expect("invalid_local_time", () => BookingRules.ValidateSchedule(dealer, DateTime.SpecifyKind(startLocal, DateTimeKind.Utc), 30, now));
BookingRules.ValidateSchedule(dealer, startLocal.Date.AddDays(1).AddHours(17.5), 30, now);
Check(BookingRules.Conflicts(start.AddMinutes(44), start.AddMinutes(74), start, end, 15), "preparação após");
Check(!BookingRules.Conflicts(start.AddMinutes(45), start.AddMinutes(75), start, end, 15), "limite exato da preparação");
Check(BookingRules.Conflicts(start.AddMinutes(-44), start.AddMinutes(-14), start, end, 15), "preparação antes");
Check(!BookingRules.Conflicts(start.AddMinutes(-45), start.AddMinutes(-15), start, end, 15), "limite anterior da preparação");
var normalized = BookingRules.NormalizeCustomer(" Lia ", "(91) 99999-9999", " LIA@EXAMPLE.COM ");
Check(normalized == ("Lia", "91999999999", "lia@example.com"), "normalização");
Expect("contact_required", () => BookingRules.NormalizeCustomer("Lia", null, null));
Expect("invalid_email", () => BookingRules.NormalizeCustomer("Lia", null, "invalido"));
Expect("invalid_phone", () => BookingRules.NormalizeCustomer("Lia", "123", null));

var appointment = new Appointment { StartUtc = now.UtcDateTime.AddHours(2), Status = AppointmentStatus.Scheduled };
BookingRules.ValidateCancellation(dealer, appointment, "Motivo", now);
Expect("cancellation_deadline", () => BookingRules.ValidateCancellation(dealer, appointment, "Motivo", now.AddSeconds(1)));
Expect("cancellation_reason_required", () => BookingRules.ValidateCancellation(dealer, appointment, " ", now));
appointment.Status = AppointmentStatus.Cancelled;
Expect("invalid_transition", () => BookingRules.ValidateCancellation(dealer, appointment, "Motivo", now));
Console.WriteLine("PASS: regras de agenda, horários, preparação, contato e cancelamento.");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception("Falha: " + message);
}
static void Expect(string code, Action action)
{
    try { action(); }
    catch (ApiException ex) when (ex.Code == code) { return; }
    throw new Exception("Esperava erro: " + code);
}
