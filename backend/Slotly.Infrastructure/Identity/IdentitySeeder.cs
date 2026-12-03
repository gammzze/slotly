using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Slotly.Application.Security;
using Slotly.Infrastructure.Persistence;

namespace Slotly.Infrastructure.Identity;

public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var db = services.GetRequiredService<AppDbContext>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        foreach (var roleName in Roles.All)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var created = await roleManager.CreateAsync(new ApplicationRole(roleName));
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Rol oluşturulamadı ({roleName}): {string.Join("; ", created.Errors.Select(e => e.Description))}");
            }
        }

        var password = configuration["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DemoPassword ayarı yok, demo kullanıcılar oluşturulmadı.");
            return;
        }

        var tenantId = await db.Tenants
            .Where(t => t.Slug == "ayse-guzellik")
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(ct);

        var demoUsers = new[]
        {
            (Email: "admin@slotly.local", FullName: "Platform Yöneticisi", Role: Roles.PlatformAdmin, TenantId: (Guid?)null),
            (Email: "owner@ayse-guzellik.local", FullName: "Ayşe Yılmaz", Role: Roles.Owner, TenantId: tenantId),
            (Email: "customer@slotly.local", FullName: "Zeynep Arslan", Role: Roles.Customer, TenantId: (Guid?)null)
        };

        foreach (var demo in demoUsers)
        {
            if (demo.Role == Roles.Owner && demo.TenantId is null)
            {
                logger.LogWarning("Demo işletme bulunamadı, owner kullanıcısı atlandı.");
                continue;
            }

            if (await userManager.FindByEmailAsync(demo.Email) is not null)
            {
                continue;
            }

            var user = new ApplicationUser
            {
                UserName = demo.Email,
                Email = demo.Email,
                EmailConfirmed = true,
                FullName = demo.FullName,
                TenantId = demo.TenantId
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Kullanıcı oluşturulamadı ({demo.Email}): {string.Join("; ", result.Errors.Select(e => e.Description))}");
            }

            await userManager.AddToRoleAsync(user, demo.Role);
        }
    }
}
