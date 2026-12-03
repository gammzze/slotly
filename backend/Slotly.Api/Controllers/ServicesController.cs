using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Slotly.Application.Security;
using Slotly.Application.Services;
using Slotly.Application.Services.Dtos;

namespace Slotly.Api.Controllers;

/// <summary>
/// İşletme panelinden hizmet yönetimi. İşletme kimliği JWT'deki tenant_id claim'inden gelir.
/// </summary>
[ApiController]
[Route("api/services")]
[Authorize(Policy = Policies.StaffOrOwner)]
public class ServicesController : ControllerBase
{
    private readonly IServiceCatalogService _services;

    public ServicesController(IServiceCatalogService services)
    {
        _services = services;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ServiceDto>>> GetAll(CancellationToken ct)
    {
        return Ok(await _services.GetAllAsync(ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ServiceDto>> GetById(Guid id, CancellationToken ct)
    {
        return Ok(await _services.GetByIdAsync(id, ct));
    }

    [HttpPost]
    [Authorize(Policy = Policies.OwnerOnly)]
    public async Task<ActionResult<ServiceDto>> Create(
        [FromBody] CreateServiceRequest request, CancellationToken ct)
    {
        var created = await _services.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }
}
