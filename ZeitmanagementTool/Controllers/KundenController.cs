using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.ViewModels.Kunden;

namespace ZeitmanagementTool.Controllers
{
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
    public class KundenController : Controller
    {
        private readonly ApplicationDbContext _context;

        public KundenController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? suchbegriff)
        {
            var suchbegriffValue = suchbegriff?.Trim();

            var query = _context.Kunden
                .Where(k => !k.IsArchived)
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(suchbegriffValue))
            {
                var suchbegriffNormalized = suchbegriffValue.ToLower();
                query = query.Where(k => (k.Name ?? string.Empty).ToLower().Contains(suchbegriffNormalized));
            }

            ViewData["Suchbegriff"] = suchbegriffValue;

            var kunden = await query
                .OrderBy(k => k.Name)
                .ToListAsync();

            return View(kunden);
        }

        public async Task<IActionResult> Archiv()
        {
            var kunden = await _context.Kunden
                .Where(k => k.IsArchived)
                .OrderByDescending(k => k.ArchivedAt)
                .ThenBy(k => k.Name)
                .ToListAsync();

            return View(kunden);
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var kunde = await _context.Kunden.FirstOrDefaultAsync(k => k.Id == id);
            if (kunde == null)
            {
                return NotFound();
            }

            // Kontext für die Detailseite: aktive Aufgaben des Kunden, Summe der erfassten
            // Zeiten und die letzte Aktivität – statt nur des nackten Namens.
            var aufgaben = await _context.Aufgaben
                .Where(a => a.KundeId == id && !a.IsArchived)
                .OrderBy(a => a.Titel)
                .Select(a => new KundeAufgabeZeileViewModel
                {
                    AufgabeId = a.AufgabeId,
                    Titel = a.Titel,
                    Status = a.Status,
                    Faelligkeitsdatum = a.Faelligkeitsdatum
                })
                .ToListAsync();

            var zeiten = await _context.Zeiterfassungen
                .Where(z => z.Aufgabe != null && z.Aufgabe.KundeId == id)
                .Select(z => new { z.Startzeit, z.Endzeit, z.PauseGesamtSekunden })
                .ToListAsync();

            var erfassteMinuten = zeiten
                .Where(z => z.Endzeit.HasValue)
                .Sum(z => Math.Max(1, (int)Math.Round((z.Endzeit!.Value - z.Startzeit).TotalMinutes) - z.PauseGesamtSekunden / 60));

            var model = new KundeDetailsViewModel
            {
                Kunde = kunde,
                Aufgaben = aufgaben,
                ErfassteMinutenGesamt = erfassteMinuten,
                LetzteAktivitaet = zeiten.Count > 0 ? zeiten.Max(z => z.Startzeit) : null
            };

            return View(model);
        }

        public IActionResult Create()
        {
            return View(new Kunde());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Kunde kunde)
        {
            kunde.Name = (kunde.Name ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(kunde.Name))
            {
                ModelState.AddModelError(nameof(kunde.Name), "Bitte geben Sie einen Kundennamen ein.");
            }
            else if (await IstNameVergebenAsync(kunde.Name))
            {
                ModelState.AddModelError(nameof(kunde.Name), "Ein Kunde mit diesem Namen existiert bereits.");
            }

            if (!ModelState.IsValid)
            {
                return View(kunde);
            }

            _context.Kunden.Add(kunde);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Speicherfehler dürfen nie stumm enden – Eingabe bleibt erhalten, Meldung wird angezeigt.
                ModelState.AddModelError(nameof(kunde.Name), "Der Kunde konnte nicht gespeichert werden. Bitte versuchen Sie es erneut.");
                return View(kunde);
            }

            TempData["KundeMessage"] = $"Kunde '{kunde.Name}' wurde angelegt.";
            return RedirectToAction(nameof(Index));
        }

        // Case-insensitive Duplikatsprüfung über die aktiven Kunden (getrimmter Name).
        private async Task<bool> IstNameVergebenAsync(string name, int? ausgenommeneId = null)
        {
            var normalized = name.ToLower();
            return await _context.Kunden.AnyAsync(k =>
                !k.IsArchived
                && (ausgenommeneId == null || k.Id != ausgenommeneId)
                && (k.Name ?? string.Empty).ToLower() == normalized);
        }

        // JSON-Endpoint für die Schnellanlage eines Kunden aus dem Aufgabenformular heraus.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateQuick([FromForm] string? name)
        {
            var trimmedName = (name ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmedName))
            {
                return BadRequest(new { error = "Bitte geben Sie einen Kundennamen ein." });
            }

            if (trimmedName.Length > 100)
            {
                return BadRequest(new { error = "Der Name darf maximal 100 Zeichen lang sein." });
            }

            var normalizedName = trimmedName.ToLower();
            var existing = await _context.Kunden
                .FirstOrDefaultAsync(k => (k.Name ?? string.Empty).ToLower() == normalizedName && !k.IsArchived);
            if (existing != null)
            {
                return Ok(new { id = existing.Id, name = existing.Name, existed = true });
            }

            var kunde = new Kunde { Name = trimmedName };
            _context.Kunden.Add(kunde);
            await _context.SaveChangesAsync();

            return Ok(new { id = kunde.Id, name = kunde.Name, existed = false });
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            // Der interne Systemkunde wird von der Tagesbericht-Logik (AUTO-STATUS, AUTO-BOOKING, SYSTEM-SAVED) über die ID referenziert.
            // Eine Umbenennung ist fachlich unzulässig, um Missverständnisse in der Darstellung zu vermeiden.
            if (id == 1)
            {
                TempData["KundeError"] = "Der interne Systemkunde kann nicht bearbeitet werden.";
                return RedirectToAction(nameof(Index));
            }

            var kunde = await _context.Kunden.FirstOrDefaultAsync(k => k.Id == id);
            if (kunde == null || kunde.IsArchived)
            {
                return NotFound();
            }

            return View(kunde);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Kunde kunde)
        {
            if (id != kunde.Id)
            {
                return NotFound();
            }

            // Schutz des internen Systemkunden auch gegen manipulierte POST-Anfragen.
            if (id == 1)
            {
                TempData["KundeError"] = "Der interne Systemkunde kann nicht bearbeitet werden.";
                return RedirectToAction(nameof(Index));
            }

            kunde.Name = (kunde.Name ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(kunde.Name))
            {
                ModelState.AddModelError(nameof(kunde.Name), "Bitte geben Sie einen Kundennamen ein.");
            }
            else if (await IstNameVergebenAsync(kunde.Name, ausgenommeneId: id))
            {
                ModelState.AddModelError(nameof(kunde.Name), "Ein Kunde mit diesem Namen existiert bereits.");
            }

            if (!ModelState.IsValid)
            {
                return View(kunde);
            }

            var existing = await _context.Kunden.FirstOrDefaultAsync(k => k.Id == id);
            if (existing == null || existing.IsArchived)
            {
                return NotFound();
            }

            existing.Name = kunde.Name;
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(kunde.Name), "Der Kunde konnte nicht gespeichert werden. Bitte versuchen Sie es erneut.");
                return View(kunde);
            }

            TempData["KundeMessage"] = $"Kunde '{kunde.Name}' wurde gespeichert.";
            return RedirectToAction(nameof(Index));
        }

        // Bestätigungsseite vor dem Archivieren. Route heißt "Archivieren" (nicht "Delete"),
        // weil fachlich archiviert und nicht gelöscht wird.
        public async Task<IActionResult> Archivieren(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var kunde = await _context.Kunden.FirstOrDefaultAsync(k => k.Id == id);
            if (kunde == null || kunde.IsArchived)
            {
                return NotFound();
            }

            return View(kunde);
        }

        [HttpPost, ActionName("Archivieren")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ArchivierenBestaetigt(int id)
        {
            var kunde = await _context.Kunden.FirstOrDefaultAsync(k => k.Id == id);
            if (kunde == null)
            {
                return RedirectToAction(nameof(Index));
            }

            // Interner Systemkunde darf nicht archiviert werden (wird für AUTO-STATUS, AUTO-BOOKING und SYSTEM-SAVED verwendet).
            if (id == 1)
            {
                TempData["KundeError"] = "Der interne Systemkunde kann nicht archiviert werden.";
                return RedirectToAction(nameof(Index));
            }

            // Referentielle Integrität: Aktive Aufgaben (Offen, In Bearbeitung, Bereit zum Testen) müssen erst abgeschlossen
            // oder archiviert werden, sonst wäre der Kunde im Aufgaben-Dropdown nicht mehr auswählbar. Erledigte Aufgaben
            // blockieren die Archivierung nicht.
            var blockingStatuses = new[] { Aufgabe.StatusOffen, Aufgabe.StatusInBearbeitung, Aufgabe.StatusFertig };
            var blockingTasks = await _context.Aufgaben
                .Where(a => a.KundeId == id && !a.IsArchived && blockingStatuses.Contains(a.Status))
                .OrderBy(a => a.Titel)
                .Select(a => new BlockingTaskInfo { Id = a.AufgabeId, Titel = a.Titel, Status = a.Status })
                .ToListAsync();

            if (blockingTasks.Count > 0)
            {
                TempData["KundeError"] = $"Der Kunde '{kunde.Name}' kann nicht archiviert werden, solange ihm noch aktive Aufgaben zugeordnet sind. Bitte zunächst die folgenden Aufgaben abschließen, archivieren oder einem anderen Kunden zuordnen.";
                TempData["KundeBlockingTasks"] = JsonSerializer.Serialize(blockingTasks);
                return RedirectToAction(nameof(Index));
            }

            if (!kunde.IsArchived)
            {
                kunde.IsArchived = true;
                kunde.ArchivedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            TempData["KundeMessage"] = $"Kunde '{kunde.Name}' wurde archiviert.";
            // Ermöglicht den "Rückgängig"-Link in der Erfolgsmeldung der Liste.
            TempData["KundeUndoId"] = id;
            return RedirectToAction(nameof(Index));
        }

        // Wird im Index per JSON-TempData rehydriert, um die blockierenden Aufgaben in der Fehlermeldung zu listen.
        public class BlockingTaskInfo
        {
            public int Id { get; set; }
            public string Titel { get; set; } = string.Empty;
            public string Status { get; set; } = string.Empty;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restore(int id, string? redirectTo = null)
        {
            var kunde = await _context.Kunden.FirstOrDefaultAsync(k => k.Id == id);
            if (kunde == null)
            {
                return NotFound();
            }

            if (kunde.IsArchived)
            {
                kunde.IsArchived = false;
                kunde.ArchivedAt = null;
                await _context.SaveChangesAsync();
                TempData["KundeMessage"] = $"Kunde '{kunde.Name}' wurde wiederhergestellt.";
            }

            // Beim "Rückgängig" aus der aktiven Liste dort bleiben, sonst zurück ins Archiv.
            return string.Equals(redirectTo, "Index", StringComparison.OrdinalIgnoreCase)
                ? RedirectToAction(nameof(Index))
                : RedirectToAction(nameof(Archiv));
        }
    }
}
