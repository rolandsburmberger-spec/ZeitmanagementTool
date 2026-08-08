using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Models.ViewModels;

namespace ZeitmanagementTool.Services;

public class ZeiterfassungKonfliktService
{
    private readonly ApplicationDbContext _context;

    public ZeiterfassungKonfliktService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<KonfliktPreviewResult> PrueferAsync(
        string benutzerId,
        DateTime neuVon,
        DateTime neuBis,
        int excludeZeiterfassungId)
    {
        var result = new KonfliktPreviewResult();

        var kandidaten = await _context.Zeiterfassungen
            .Include(z => z.Aufgabe)
            .Where(z => z.BenutzerId == benutzerId)
            .Where(z => z.ZeiterfassungId != excludeZeiterfassungId)
            .Where(z => z.Endzeit != null)
            .Where(z => z.Startzeit.Date == neuVon.Date)
            .ToListAsync();

        foreach (var z in kandidaten)
        {
            var von = z.Startzeit;
            var bis = z.Endzeit!.Value;
            var titel = z.Aufgabe?.Titel ?? "Aufgabe";

            // No overlap
            if (neuBis <= von || neuVon >= bis)
                continue;

            // Sonderfall: new window completely inside existing entry → block save
            if (neuVon >= von && neuBis <= bis)
            {
                result.IstSpeichernErlaubt = false;
                result.Fehlermeldung = $"Der neue Zeitraum liegt vollständig innerhalb von '{titel}' – bitte die andere Zeiterfassung zuerst anpassen.";
                return result;
            }

            var ursprDauer = (int)Math.Round((bis - von).TotalMinutes);

            // Full deletion: existing entry completely inside new window
            if (von >= neuVon && bis <= neuBis)
            {
                result.Loeschungen.Add(new KonfliktEintrag
                {
                    ZeiterfassungId = z.ZeiterfassungId,
                    AufgabeTitel = titel,
                    UrspruenglichVon = von,
                    UrspruenglichBis = bis,
                    UrspruenglichDauerMinuten = ursprDauer,
                    BeschreibungFuerPrompt = $"Wird komplett gelöscht: '{titel}' ({von:HH:mm}–{bis:HH:mm}, {ursprDauer} Min.)"
                });
                continue;
            }

            // Left trim: new window covers the beginning of existing (neuVon <= von, neuBis cuts into it)
            if (neuVon <= von && neuBis > von && neuBis < bis)
            {
                var neuVonEntry = neuBis;
                var neuBisEntry = bis;
                var neuDauer = Math.Max(0, (int)Math.Round((neuBisEntry - neuVonEntry).TotalMinutes) - z.PauseGesamtMinuten);
                var abzugMin = (int)Math.Round((neuBis - von).TotalMinutes);

                result.Kuerzungen.Add(new KonfliktEintrag
                {
                    ZeiterfassungId = z.ZeiterfassungId,
                    AufgabeTitel = titel,
                    UrspruenglichVon = von,
                    UrspruenglichBis = bis,
                    UrspruenglichDauerMinuten = ursprDauer,
                    NeuVon = neuVonEntry,
                    NeuBis = neuBisEntry,
                    NeuDauerMinuten = neuDauer,
                    BeschreibungFuerPrompt = $"'{titel}': {abzugMin} Min. ({von:HH:mm}–{neuBis:HH:mm}) werden abgezogen. Neuer Zeitraum: {neuVonEntry:HH:mm}–{neuBisEntry:HH:mm} ({neuDauer} Min.)"
                });
                continue;
            }

            // Right trim: new window covers the end of existing (neuVon cuts in, neuBis >= bis)
            if (neuVon > von && neuVon < bis && neuBis >= bis)
            {
                var neuVonEntry = von;
                var neuBisEntry = neuVon;
                var neuDauer = Math.Max(0, (int)Math.Round((neuBisEntry - neuVonEntry).TotalMinutes) - z.PauseGesamtMinuten);
                var abzugMin = (int)Math.Round((bis - neuVon).TotalMinutes);

                result.Kuerzungen.Add(new KonfliktEintrag
                {
                    ZeiterfassungId = z.ZeiterfassungId,
                    AufgabeTitel = titel,
                    UrspruenglichVon = von,
                    UrspruenglichBis = bis,
                    UrspruenglichDauerMinuten = ursprDauer,
                    NeuVon = neuVonEntry,
                    NeuBis = neuBisEntry,
                    NeuDauerMinuten = neuDauer,
                    BeschreibungFuerPrompt = $"'{titel}': {abzugMin} Min. ({neuVon:HH:mm}–{bis:HH:mm}) werden abgezogen. Neuer Zeitraum: {neuVonEntry:HH:mm}–{neuBisEntry:HH:mm} ({neuDauer} Min.)"
                });
            }
        }

        result.HatKonflikt = result.Kuerzungen.Count > 0 || result.Loeschungen.Count > 0;
        return result;
    }

    // Applies conflict resolution to tracked entities without calling SaveChangesAsync.
    public async Task WendeKonflikteAnAsync(KonfliktPreviewResult preview)
    {
        var idsToDelete = preview.Loeschungen.Select(l => l.ZeiterfassungId).ToHashSet();
        if (idsToDelete.Count > 0)
        {
            var toDelete = await _context.Zeiterfassungen
                .Where(z => idsToDelete.Contains(z.ZeiterfassungId))
                .ToListAsync();
            _context.Zeiterfassungen.RemoveRange(toDelete);
        }

        foreach (var kuerzung in preview.Kuerzungen)
        {
            var z = await _context.Zeiterfassungen.FindAsync(kuerzung.ZeiterfassungId);
            if (z == null) continue;
            z.Startzeit = kuerzung.NeuVon!.Value;
            z.Endzeit = kuerzung.NeuBis!.Value;
            z.UpdatedAt = DateTime.UtcNow;
        }
    }
}
