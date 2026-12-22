using Microsoft.AspNetCore.Mvc;
using VehicleApi.DTOs;
using VehicleApi.Interfaces;

namespace VehicleApi.Controllers;

[ApiController]
[Route("api/vehicles")]
public class VehiclesController(IVehicleService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<VehicleResponse>>> GetAll(
        [FromQuery] Guid? dealershipId, [FromQuery] bool? available, CancellationToken ct) =>
        Ok(await service.GetAllAsync(dealershipId, available, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<VehicleResponse>> GetById(Guid id, CancellationToken ct)
    {
        var vehicle = await service.GetByIdAsync(id, ct);
        return vehicle is null ? NotFound() : Ok(vehicle);
    }

    [HttpPost]
    public async Task<ActionResult<VehicleResponse>> Create(VehicleRequest request, CancellationToken ct)
    {
        var vehicle = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = vehicle.Id }, vehicle);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<VehicleResponse>> Update(Guid id, VehicleRequest request, CancellationToken ct) =>
        Ok(await service.UpdateAsync(id, request, ct));
}
