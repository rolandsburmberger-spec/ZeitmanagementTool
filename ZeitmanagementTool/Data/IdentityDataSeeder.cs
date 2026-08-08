using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using ZeitmanagementTool.Configuration;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.Data
{
    // Initialisiert/Seedet beim Start Rollen und einen Standard-Admin.
    public static class IdentityDataSeeder
    {
        public static async Task SeedAsync(IServiceProvider serviceProvider)
        {
            // Erstellt ein Scope, um benötigte Services zu erhalten (RoleManager, UserManager, Optionen).
            using var scope = serviceProvider.CreateScope();
            // Holt die benötigten Services aus dem Scope.
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var options = scope.ServiceProvider.GetRequiredService<IOptions<IdentitySeedOptions>>().Value;

            // Alle benötigten Rollen anlegen, falls sie fehlen.
            foreach (var roleName in RoleNames.All)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    await roleManager.CreateAsync(new IdentityRole(roleName));
                }
            }

            // Standard-Admin per Konfiguration anlegen.
            var admin = await userManager.FindByEmailAsync(options.AdminEmail);
            // Wenn der Admin nicht existiert, wird er mit den angegebenen Daten erstellt.
            if (admin == null)
            {
                admin = new ApplicationUser
                {
                    UserName = options.AdminEmail,
                    Email = options.AdminEmail,
                    Vorname = options.AdminVorname,
                    Nachname = options.AdminNachname,
                    Aktiv = true,
                    EmailConfirmed = true
                };

                var createResult = await userManager.CreateAsync(admin, options.AdminPassword);
                if (!createResult.Succeeded)
                {
                    var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Standard-Admin konnte nicht erstellt werden: {errors}");
                }
            }

            // Admin erhält die komplette Rollen-Hierarchie.
            var rolesToAssign = RoleNames.ExpandHierarchy(RoleNames.Admin);
            var currentRoles = await userManager.GetRolesAsync(admin);
            // Berechnet die fehlenden Rollen, die dem Admin zugewiesen werden müssen.
            var missingRoles = rolesToAssign.Except(currentRoles, StringComparer.OrdinalIgnoreCase).ToList();
            if (missingRoles.Count > 0)
            {
                var roleResult = await userManager.AddToRolesAsync(admin, missingRoles);
                if (!roleResult.Succeeded)
                {
                    // Wenn das Zuweisen der Rollen fehlschlägt, werden die Fehler gesammelt und eine Ausnahme geworfen.
                    var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Rollen konnten dem Standard-Admin nicht zugewiesen werden: {errors}");
                }
            }
        }
    }
}
