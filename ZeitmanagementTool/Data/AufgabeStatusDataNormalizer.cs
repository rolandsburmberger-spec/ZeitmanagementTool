using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.Data
{
    public static class AufgabeStatusDataNormalizer
    {
        public static async Task NormalizeAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var tasks = await context.Aufgaben
                .Where(a => a.Status == null
                            || a.Status == ""
                            || a.Status == Aufgabe.StatusPausiert
                            || (a.Status != Aufgabe.StatusOffen
                                && a.Status != Aufgabe.StatusInBearbeitung
                                && a.Status != Aufgabe.StatusFertig
                                && a.Status != Aufgabe.StatusErledigt)
                            || (a.IsArchived
                                && a.Status != Aufgabe.StatusFertig
                                && a.Status != Aufgabe.StatusErledigt))
                .ToListAsync();

            if (tasks.Count == 0)
            {
                return;
            }

            foreach (var task in tasks)
            {
                task.Status = Aufgabe.NormalisiereStatus(task.Status);

                if (task.IsArchived && !task.IstErledigtStatus())
                {
                    task.Status = Aufgabe.StatusErledigt;
                    task.ErledigtAm ??= DateTime.UtcNow;
                }
            }

            await context.SaveChangesAsync();
        }
    }
}
