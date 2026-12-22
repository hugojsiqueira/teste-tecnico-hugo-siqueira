using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VehicleApi.Data;
using VehicleApi.DTOs;

namespace VehicleApi.Controllers;

[ApiController]
[Route("api/dealerships")]
public class DealershipsController(AppDbContext context) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DealershipResponse>>> GetAll(CancellationToken ct) =>
        Ok(await context.Dealerships.AsNoTracking().OrderBy(d => d.Name)
            .Select(d => new DealershipResponse(
                d.Id, d.Name, d.TimeZoneId, d.OpensAtMinute, d.ClosesAtMinute, d.OpenDaysMask,
                d.MinLeadMinutes, d.MaxAdvanceDays, d.PreparationMinutes, d.MinCancelMinutes,
                d.MinDurationMinutes, d.MaxDurationMinutes)).ToListAsync(ct));
}
