using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.Services
{
    public class AufgabenArchivService : IAufgabenArchivService
    {
        private readonly ApplicationDbContext _context;

        public AufgabenArchivService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<bool> ArchiveTaskAsync(int aufgabeId, CancellationToken cancellationToken = default)
        {
            var task = await _context.Aufgaben.FirstOrDefaultAsync(a => a.AufgabeId == aufgabeId, cancellationToken);
            if (task == null || task.IsArchived)
            {
                return false;
            }

            // Noch offene Zeiterfassungen (aktiv oder unterbrochen) sauber abschließen, bevor die Aufgabe archiviert wird.
            // Nach der Archivierung wären sie über die regulären Endpunkte (Stop/Pause/Resume) nicht mehr zugänglich.
            var openTrackings = await _context.Zeiterfassungen
                .Where(z => z.AufgabeId == aufgabeId && (z.IstAktiv || z.IstUnterbrochen))
                .ToListAsync(cancellationToken);

            foreach (var tracking in openTrackings)
            {
                CloseOpenTracking(tracking);

                // Kurzzeit-Regel (>= 60 Sekunden Netto) gilt einheitlich – versehentlich kurz laufende Trackings werden verworfen.
                var nettoSek = Math.Max(0, (int)(tracking.Endzeit!.Value - tracking.Startzeit).TotalSeconds - tracking.PauseGesamtSekunden);
                if (nettoSek < 60)
                {
                    _context.Zeiterfassungen.Remove(tracking);
                }
            }

            if (!task.IstErledigtStatus())
            {
                task.Status = Aufgabe.StatusErledigt;
            }

            task.ErledigtAm ??= DateTime.UtcNow;

            task.IsArchived = true;
            task.ArchivedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);

            return true;
        }

        public async Task<bool> RestoreTaskAsync(int aufgabeId, CancellationToken cancellationToken = default)
        {
            var task = await _context.Aufgaben.FirstOrDefaultAsync(a => a.AufgabeId == aufgabeId, cancellationToken);
            if (task == null || !task.IsArchived)
            {
                return false;
            }

            task.IsArchived = false;
            task.ArchivedAt = null;
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        // Bringt eine offene Zeiterfassung in einen konsistenten Abschlusszustand (Endzeit, Pause finalisiert, Statusflags zurückgesetzt),
        // ohne den Tagesbericht zu synchronisieren. Die Synchronisation übernimmt der TagesberichteController beim nächsten Öffnen des Berichts.
        private static void CloseOpenTracking(Zeiterfassung tracking)
        {
            DateTime now = DateTime.Now;

            if (tracking.IstPausiert && tracking.PauseStartzeit.HasValue)
            {
                var pauseSek = (int)Math.Max(0, (now - tracking.PauseStartzeit.Value).TotalSeconds);
                tracking.PauseGesamtSekunden += pauseSek;
                tracking.PauseGesamtMinuten = (int)Math.Round(tracking.PauseGesamtSekunden / 60.0);
            }

            if (!tracking.Endzeit.HasValue)
            {
                tracking.Endzeit = tracking.UnterbrochenAm ?? now;
            }

            tracking.IstAktiv = false;
            tracking.IstPausiert = false;
            tracking.PauseStartzeit = null;
            tracking.IstUnterbrochen = false;
            tracking.UnterbrochenAm = null;
            tracking.UpdatedAt = DateTime.UtcNow;
        }
    }
}
