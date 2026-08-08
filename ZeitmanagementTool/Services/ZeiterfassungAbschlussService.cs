using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.Services;

// Beendet aktive Zeiterfassungen einer Aufgabe und synchronisiert sie in den jeweiligen Tagesbericht.
// Wird verwendet, wenn der Aufgaben-Status auf "Erledigt"/"Bereit zum Testen" gesetzt wird, damit
// noch laufende Stoppuhren nicht weiterzählen.
public class ZeiterfassungAbschlussService
{
    private const string AutoTimeEntryPrefix = TagesberichtConstants.AutoTimeEntryPrefix;

    private readonly ApplicationDbContext _context;

    public ZeiterfassungAbschlussService(ApplicationDbContext context)
    {
        _context = context;
    }

    // Stoppt alle aktiven Zeiterfassungen für die Aufgabe (über alle Benutzer hinweg) und synchronisiert
    // den jeweiligen Tagesbericht-Eintrag. Speichert die Änderungen am Ende einmalig.
    public async Task StopActiveTrackingsForAufgabeAsync(int aufgabeId)
    {
        var entries = await _context.Zeiterfassungen
            .Include(z => z.Tagesbericht)
            .Where(z => z.AufgabeId == aufgabeId && z.IstAktiv)
            .ToListAsync();

        if (entries.Count == 0)
        {
            return;
        }

        foreach (var entry in entries)
        {
            await StopAsync(entry);
        }

        await _context.SaveChangesAsync();
    }

    // Stop-Logik analog zu ZeiterfassungenController.Stop: Pause schließen,
    // Endzeit setzen und in den Tagesbericht synchronisieren.
    private async Task StopAsync(Zeiterfassung entry)
    {
        var now = DateTime.Now;

        if (entry.IstPausiert && entry.PauseStartzeit.HasValue)
        {
            var pauseSek = (int)Math.Max(0, (now - entry.PauseStartzeit.Value).TotalSeconds);
            entry.PauseGesamtSekunden += pauseSek;
            entry.PauseGesamtMinuten = (int)Math.Round(entry.PauseGesamtSekunden / 60.0);
        }

        // Eine noch offene Unterbrechung wird beim Stop als Pause verbucht statt verworfen.
        if (entry.IstUnterbrochen && entry.UnterbrochenAm.HasValue)
        {
            var unterbrSek = (int)Math.Max(0, (now - entry.UnterbrochenAm.Value).TotalSeconds);
            entry.PauseGesamtSekunden += unterbrSek;
            entry.PauseGesamtMinuten = (int)Math.Round(entry.PauseGesamtSekunden / 60.0);
        }

        // Auch Kurz-Erfassungen unter 60s behalten – der Tagesbericht rundet auf 1 Minute auf.
        entry.Endzeit = now;
        entry.IstAktiv = false;
        entry.IstPausiert = false;
        entry.PauseStartzeit = null;
        entry.IstUnterbrochen = false;
        entry.UnterbrochenAm = null;
        entry.UpdatedAt = DateTime.UtcNow;

        await SyncTagesberichtEntryFromTrackingAsync(entry);
    }

    // Erstellt oder aktualisiert den Auto-Time-Eintrag im Tagesbericht. Identisch zur Logik in
    // ZeiterfassungenController, damit der Status-Erledigt-Pfad denselben Tagesbericht-Eintrag erzeugt.
    private async Task SyncTagesberichtEntryFromTrackingAsync(Zeiterfassung tracking)
    {
        if (!tracking.Endzeit.HasValue)
        {
            return;
        }

        var aufgabe = await _context.Aufgaben
            .Include(a => a.Kommentare)
                .ThenInclude(k => k.Benutzer)
            .FirstOrDefaultAsync(a => a.AufgabeId == tracking.AufgabeId);

        if (aufgabe == null)
        {
            return;
        }

        var customerId = aufgabe.KundeId.HasValue && aufgabe.KundeId.Value > 0 ? aufgabe.KundeId.Value : 0;
        if (customerId <= 0)
        {
            return;
        }

        var markerTitle = BuildAutoTimeEntryTitle(tracking.ZeiterfassungId, aufgabe.Titel);
        var markerPrefix = BuildAutoTimeEntryMarkerPrefix(tracking.ZeiterfassungId);
        var comments = aufgabe.Kommentare
            .Where(k => k.Erstellungsdatum.Date == tracking.Startzeit.Date)
            .OrderBy(k => k.Erstellungsdatum)
            .ToList();

        var description = BuildTrackingDescription(comments);

        var existing = await _context.TagesberichtEintraege
            .FirstOrDefaultAsync(e => e.TagesberichtId == tracking.TagesberichtId && e.Titel.StartsWith(markerPrefix));

        // Sekundengenau rechnen (Pausen unter einer Minute gingen sonst verloren);
        // mindestens 1 Minute buchen, damit auch Kurz-Erfassungen im Tagesbericht sichtbar sind.
        var duration = Math.Max(1, (int)Math.Round(
            ((tracking.Endzeit.Value - tracking.Startzeit).TotalSeconds - Math.Max(0, tracking.PauseGesamtSekunden)) / 60.0));

        if (existing == null)
        {
            existing = new TagesberichtEintrag
            {
                TagesberichtId = tracking.TagesberichtId,
                KundeId = customerId,
                AufgabeId = tracking.AufgabeId,
                Titel = markerTitle,
                Beschreibung = description,
                Von = tracking.Startzeit,
                Bis = tracking.Endzeit.Value,
                DauerMinuten = duration,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _context.TagesberichtEintraege.Add(existing);
        }
        else
        {
            existing.KundeId = customerId;
            existing.AufgabeId = tracking.AufgabeId;
            existing.Titel = markerTitle;
            existing.Beschreibung = description;
            existing.Von = tracking.Startzeit;
            existing.Bis = tracking.Endzeit.Value;
            existing.DauerMinuten = duration;
            existing.UpdatedAt = DateTime.UtcNow;
        }
    }

    private static string BuildAutoTimeEntryTitle(int zeiterfassungId, string? taskTitle)
    {
        var title = string.IsNullOrWhiteSpace(taskTitle) ? "Aufgabe" : taskTitle.Trim();
        return $"{AutoTimeEntryPrefix} #{zeiterfassungId} {title}";
    }

    private static string BuildAutoTimeEntryMarkerPrefix(int zeiterfassungId)
    {
        return $"{AutoTimeEntryPrefix} #{zeiterfassungId} ";
    }

    private static string BuildTrackingDescription(IEnumerable<Kommentar> comments)
    {
        var items = comments.ToList();
        if (items.Count == 0)
        {
            return "Automatisch aus Zeiterfassung erzeugt.";
        }

        var lines = new List<string>
        {
            "Automatisch aus Zeiterfassung erzeugt.",
            "Kommentare des Tages:"
        };

        foreach (var comment in items)
        {
            var author = comment.Benutzer?.VollstaendigerName ?? comment.Benutzer?.Email ?? "Unbekannt";
            lines.Add($"- {comment.Erstellungsdatum:HH:mm} {author}: {comment.Inhalt}");
        }

        return string.Join(Environment.NewLine, lines);
    }
}
