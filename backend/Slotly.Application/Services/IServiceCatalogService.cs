using Slotly.Application.Services.Dtos;

namespace Slotly.Application.Services;

/// <summary>
/// Oturumdaki kullanıcının işletmesine ait hizmetler.
/// İşletme kimliği her zaman JWT'deki tenant_id claim'inden gelir.
/// </summary>
public interface IServiceCatalogService
{
    Task<IReadOnlyList<ServiceDto>> GetAllAsync(CancellationToken ct = default);
    Task<ServiceDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ServiceDto> CreateAsync(CreateServiceRequest request, CancellationToken ct = default);
}
