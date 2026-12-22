using Microsoft.EntityFrameworkCore;
using VehicleApi.Data;
using VehicleApi.DTOs;
using VehicleApi.Entities;
using VehicleApi.Exceptions;
using VehicleApi.Interfaces;

namespace VehicleApi.Services;

public class AppointmentService(AppDbContext context, TimeProvider clock) : IAppointmentService
{
    public async Task<AppointmentResponse> CreateAsync(CreateAppointmentRequest request, CancellationToken ct)
    {
        var normalized = BookingRules.NormalizeCustomer(request.CustomerName, request.Phone, request.Email);
        var vehicleId = request.VehicleId.ToString();
        var dealershipId = request.DealershipId.ToString();

        // Oracle READ COMMITTED: a consulta de conflitos ocorre somente depois
        // do lock, portanto vê qualquer reserva confirmada pelo pedido anterior.
        await using var tx = await context.Database.BeginTransactionAsync(ct);
        if (!await VehicleLock.AcquireAsync(context, vehicleId, ct))
            throw ApiException.NotFound("vehicle_not_found", "Veículo não encontrado.");

        var vehicle = await context.Vehicles.Include(v => v.Dealership)
            .SingleAsync(v => v.Id == vehicleId, ct);

        if (vehicle.DealershipId != dealershipId)
            throw ApiException.BadRequest("vehicle_wrong_dealership", "O veículo não pertence à unidade escolhida.");
        if (!vehicle.IsAvailable)
            throw ApiException.Conflict("vehicle_unavailable", "O veículo não está disponível para agendamento.");

        var now = clock.GetUtcNow();
        var dealer = vehicle.Dealership;
        var (start, end) = BookingRules.ValidateSchedule(dealer, request.StartLocal, request.DurationMinutes, now);
        var preparation = dealer.PreparationMinutes;

        // Pré-calculamos ambos os limites para a consulta usar comparações
        // diretas de timestamps, evitando funções específicas do provider.
        var earliestEnd = start.AddMinutes(-preparation);
        var latestStart = end.AddMinutes(preparation);

        var conflict = await context.Appointments.AnyAsync(a =>
            a.VehicleId == vehicleId && a.Status == AppointmentStatus.Scheduled &&
            a.StartUtc < latestStart && a.EndUtc > earliestEnd, ct);

        if (conflict)
            throw ApiException.Conflict("schedule_conflict", "O veículo já possui um agendamento nesse horário ou no intervalo de preparação.");

        var customer = new Customer { Name = normalized.Name, Phone = normalized.Phone, Email = normalized.Email };
        var appointment = new Appointment
        {
            DealershipId = dealershipId, Dealership = dealer, VehicleId = vehicleId, Vehicle = vehicle,
            CustomerId = customer.Id, Customer = customer, StartUtc = start, EndUtc = end,
            DurationMinutes = request.DurationMinutes, CreatedAtUtc = now.UtcDateTime
        };

        context.Customers.Add(customer);
        context.Appointments.Add(appointment);
        await context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(appointment);
    }

    public async Task<List<AppointmentResponse>> ListAsync(Guid dealershipId, DateOnly? from, DateOnly? to, Guid? vehicleId, AppointmentStatus? status, CancellationToken ct)
    {
        var dealer = await context.Dealerships.AsNoTracking()
            .SingleOrDefaultAsync(d => d.Id == dealershipId.ToString(), ct)
            ?? throw ApiException.NotFound("dealership_not_found", "Concessionária não encontrada.");

        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw ApiException.BadRequest("invalid_period", "A data inicial deve ser anterior ou igual à data final.");
        if (to == DateOnly.MaxValue)
            throw ApiException.BadRequest("invalid_period", "A data final está fora do intervalo aceito.");
        if (status.HasValue && !Enum.IsDefined(status.Value))
            throw ApiException.BadRequest("invalid_status", "Status de agendamento inválido.");

        var zone = BookingRules.TimeZone(dealer);
        var query = context.Appointments.AsNoTracking().Where(a => a.DealershipId == dealer.Id);
        if (from is DateOnly first)
        {
            var start = BookingRules.LocalToUtc(first.ToDateTime(TimeOnly.MinValue), zone);
            query = query.Where(a => a.StartUtc >= start);
        }
        if (to is DateOnly last)
        {
            var end = BookingRules.LocalToUtc(last.AddDays(1).ToDateTime(TimeOnly.MinValue), zone);
            query = query.Where(a => a.StartUtc < end);
        }
        if (vehicleId is Guid vehicle) query = query.Where(a => a.VehicleId == vehicle.ToString());
        if (status is AppointmentStatus state) query = query.Where(a => a.Status == state);

        var appointments = await query.Include(a => a.Vehicle).Include(a => a.Customer)
            .OrderBy(a => a.StartUtc).ThenBy(a => a.Id).ToListAsync(ct);
        return appointments.Select(Map).ToList();
    }

    public async Task<AppointmentResponse> GetAsync(Guid id, CancellationToken ct)
    {
        var appointment = await context.Appointments.AsNoTracking()
            .Include(a => a.Vehicle).Include(a => a.Customer)
            .SingleOrDefaultAsync(a => a.Id == id.ToString(), ct)
            ?? throw ApiException.NotFound("appointment_not_found", "Agendamento não encontrado.");
        return Map(appointment);
    }

    public async Task<AppointmentResponse> CancelAsync(Guid id, CancelAppointmentRequest request, CancellationToken ct)
    {
        await using var tx = await context.Database.BeginTransactionAsync(ct);
        var vehicleId = await context.Appointments.AsNoTracking()
            .Where(a => a.Id == id.ToString()).Select(a => a.VehicleId).SingleOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("appointment_not_found", "Agendamento não encontrado.");

        if (!await VehicleLock.AcquireAsync(context, vehicleId, ct))
            throw ApiException.NotFound("vehicle_not_found", "Veículo não encontrado.");

        var appointment = await context.Appointments.Include(a => a.Vehicle)
            .Include(a => a.Dealership).Include(a => a.Customer).SingleAsync(a => a.Id == id.ToString(), ct);

        var now = clock.GetUtcNow();
        BookingRules.ValidateCancellation(appointment.Dealership, appointment, request.Reason, now);
        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancellationReason = request.Reason.Trim();
        appointment.CancelledAtUtc = now.UtcDateTime;

        await context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(appointment);
    }

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static AppointmentResponse Map(Appointment a) => new(
        a.Id, a.DealershipId, a.VehicleId, a.Vehicle.Brand, a.Vehicle.Model, a.Vehicle.Code,
        a.CustomerId, a.Customer.Name, a.Customer.Phone, a.Customer.Email,
        Utc(a.StartUtc), Utc(a.EndUtc), a.DurationMinutes, a.Status, Utc(a.CreatedAtUtc),
        a.CancelledAtUtc is DateTime cancelled ? Utc(cancelled) : null, a.CancellationReason);
}
