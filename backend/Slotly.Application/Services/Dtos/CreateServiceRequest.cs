namespace Slotly.Application.Services.Dtos;

// TenantId istemciden alınmaz; oturumdaki kullanıcının işletmesi kullanılır.
public record CreateServiceRequest(
    string Name,
    string? Description,
    int DurationMinutes,
    int BufferMinutes,
    decimal Price);
