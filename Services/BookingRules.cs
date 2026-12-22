using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using VehicleApi.Entities;
using VehicleApi.Exceptions;

namespace VehicleApi.Services;

public static class BookingRules
{
    public static TimeZoneInfo TimeZone(Dealership dealership) =>
        TimeZoneInfo.FindSystemTimeZoneById(dealership.TimeZoneId);

    public static DateTime LocalToUtc(DateTime local, TimeZoneInfo zone)
    {
        // Um horário com offset ou ambíguo não é aceito: evitamos interpretar
        // uma hora de outro fuso como se fosse a hora da concessionária.
        if (local.Kind != DateTimeKind.Unspecified || zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local))
            throw ApiException.BadRequest("invalid_local_time", "Informe um horário local válido, sem offset.");

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    public static (DateTime StartUtc, DateTime EndUtc) ValidateSchedule(
        Dealership dealership, DateTime startLocal, int durationMinutes, DateTimeOffset now)
    {
        if (durationMinutes < dealership.MinDurationMinutes || durationMinutes > dealership.MaxDurationMinutes)
            throw ApiException.BadRequest("invalid_duration",
                $"A duração deve estar entre {dealership.MinDurationMinutes} e {dealership.MaxDurationMinutes} minutos.");

        var zone = TimeZone(dealership);
        var startUtc = LocalToUtc(startLocal, zone);
        if (startUtc < now.UtcDateTime.AddMinutes(dealership.MinLeadMinutes))
            throw ApiException.BadRequest("minimum_notice", $"Agende com antecedência mínima de {dealership.MinLeadMinutes} minutos.");

        if (startUtc > now.UtcDateTime.AddDays(dealership.MaxAdvanceDays))
            throw ApiException.BadRequest("maximum_advance", $"Agende até {dealership.MaxAdvanceDays} dias de antecedência.");

        var endUtc = startUtc.AddMinutes(durationMinutes);
        var endLocal = TimeZoneInfo.ConvertTimeFromUtc(endUtc, zone);
        var opening = startLocal.Date.AddMinutes(dealership.OpensAtMinute);
        var closing = startLocal.Date.AddMinutes(dealership.ClosesAtMinute);
        bool openDay = (dealership.OpenDaysMask & (1 << (int)startLocal.DayOfWeek)) != 0;
        if (!openDay || startLocal < opening || endLocal > closing)
            throw ApiException.BadRequest("outside_business_hours", "O test drive deve começar e terminar durante o funcionamento da unidade.");

        return (startUtc, endUtc);
    }

    public static (string Name, string? Phone, string? Email) NormalizeCustomer(string name, string? phone, string? email)
    {
        name = name.Trim();
        if (name.Length < 2)
            throw ApiException.BadRequest("invalid_name", "Informe o nome do cliente.");

        phone = string.IsNullOrWhiteSpace(phone) ? null : Regex.Replace(phone.Trim(), @"[\s().-]", "");
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

        if (phone is not null && !Regex.IsMatch(phone, @"^\+?[0-9]{8,15}$"))
            throw ApiException.BadRequest("invalid_phone", "Informe um telefone com 8 a 15 dígitos, incluindo DDD quando aplicável.");
        if (email is not null && (email.Length > 254 || !new EmailAddressAttribute().IsValid(email)))
            throw ApiException.BadRequest("invalid_email", "Informe um e-mail válido.");
        if (phone is null && email is null)
            throw ApiException.BadRequest("contact_required", "Informe pelo menos um telefone ou e-mail válido.");

        return (name, phone, email);
    }

    public static bool Conflicts(DateTime start, DateTime end, DateTime existingStart, DateTime existingEnd, int preparationMinutes) =>
        start < existingEnd.AddMinutes(preparationMinutes) && existingStart < end.AddMinutes(preparationMinutes);

    public static void ValidateCancellation(Dealership dealership, Appointment appointment, string reason, DateTimeOffset now)
    {
        if (appointment.Status != AppointmentStatus.Scheduled)
            throw ApiException.Conflict("invalid_transition", "Somente agendamentos ativos podem ser cancelados.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw ApiException.BadRequest("cancellation_reason_required", "Informe um motivo de cancelamento válido.");
        if (now.UtcDateTime > appointment.StartUtc.AddMinutes(-dealership.MinCancelMinutes))
            throw ApiException.Conflict("cancellation_deadline", $"O cancelamento direto encerra {dealership.MinCancelMinutes} minutos antes do test drive.");
    }
}
