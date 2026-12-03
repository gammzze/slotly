using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Slotly.Application.Common;
using Slotly.Application.Exceptions;
using Slotly.Application.Services.Dtos;
using Slotly.Domain.Entities;

namespace Slotly.Application.Services;

public class ServiceCatalogService : IServiceCatalogService
{
    private readonly IAppDbContext _db;
    private readonly IValidator<CreateServiceRequest> _createValidator;
    private readonly ICurrentUser _currentUser;

    public ServiceCatalogService(
        IAppDbContext db,
        IValidator<CreateServiceRequest> createValidator,
        ICurrentUser currentUser)
    {
        _db = db;
        _createValidator = createValidator;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<ServiceDto>> GetAllAsync(CancellationToken ct = default)
    {
        var tenantId = _currentUser.RequireTenantId();

        return await _db.Services
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && !s.IsDeleted)
            .OrderBy(s => s.Name)
            .Select(s => ToDto(s))
            .ToListAsync(ct);
    }

    public async Task<ServiceDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = _currentUser.RequireTenantId();

        // Başka işletmenin kaydı 403 değil 404 döner: kaydın varlığı bile sızdırılmaz.
        var service = await _db.Services
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId && !s.IsDeleted, ct)
            ?? throw new NotFoundException("Hizmet", id);

        return ToDto(service);
    }

    public async Task<ServiceDto> CreateAsync(CreateServiceRequest request, CancellationToken ct = default)
    {
        var tenantId = _currentUser.RequireTenantId();

        var validation = await _createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

            throw new Exceptions.ValidationException(errors);
        }

        var tenantExists = await _db.Tenants.AnyAsync(t => t.Id == tenantId && !t.IsDeleted, ct);
        if (!tenantExists)
        {
            throw new NotFoundException("İşletme", tenantId);
        }

        var service = new Service(tenantId, request.Name, request.DurationMinutes, request.Price)
        {
            Description = request.Description,
            BufferMinutes = request.BufferMinutes
        };

        _db.Services.Add(service);
        await _db.SaveChangesAsync(ct);

        return ToDto(service);
    }

    private static ServiceDto ToDto(Service s) =>
        new(s.Id, s.Name, s.Description, s.DurationMinutes, s.BufferMinutes, s.Price, s.IsActive);
}
