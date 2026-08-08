using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.Services;
using ZeitmanagementTool.ViewModels.Aufgaben;

namespace ZeitmanagementTool.Controllers
{
    [Authorize]
    public class KommentareController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly INotificationService _notificationService;

        public KommentareController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            INotificationService notificationService)
        {
            _context = context;
            _userManager = userManager;
            _notificationService = notificationService;
        }

        // POST: Kommentare/Create - wird von der Details-Seite der Aufgabe aufgerufen
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int aufgabeId, [Bind(Prefix = "NeuerKommentar")] KommentarCreateViewModel model)
        {
            var aufgabe = await LoadTaskForDetailsAsync(aufgabeId);
            if (aufgabe == null)
            {
                return NotFound();
            }

            if (aufgabe.IsArchived)
            {
                return BadRequest("Archivierte Aufgaben sind nur lesbar.");
            }

            if (!CanCommentTask(aufgabe))
            {
                return Forbid();
            }

            model.Inhalt = (model.Inhalt ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(model.Inhalt))
            {
                ModelState.AddModelError(nameof(model.Inhalt), "Bitte geben Sie einen Kommentar ein.");
            }

            if (!ModelState.IsValid)
            {
                return View("~/Views/Aufgaben/Details.cshtml", BuildDetailsViewModel(aufgabe, model));
            }

            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return Forbid();
            }

            // Trimt den Inhalt, um unnötige Leerzeichen zu entfernen
            var kommentar = new Kommentar
            {
                AufgabeId = aufgabe.AufgabeId,
                BenutzerId = currentUserId,
                Inhalt = model.Inhalt.Trim(),
                Erstellungsdatum = DateTime.Now
            };

            _context.Kommentare.Add(kommentar);
            await _context.SaveChangesAsync();

            // Sichtbares Feedback: Wer wurde durch den Kommentar benachrichtigt?
            var kommentarMessage = "Kommentar gespeichert.";

            if (IsEmployeeOnly() && model.ManagerBenachrichtigen)
            {
                var author = await _userManager.FindByIdAsync(currentUserId);
                var authorName = author?.VollstaendigerName ?? author?.Email ?? "Mitarbeiter";
                var kundenName = aufgabe.Kunde?.Name ?? "ohne Kundenzuordnung";

                await _notificationService.NotifyTaskCreatorAndAdminsAsync(aufgabe.ErstelltVonBenutzerId, new NotificationCreateRequest
                {
                    Titel = "Kommentar durch Mitarbeiter",
                    Nachricht = $"Zur Aufgabe '{aufgabe.Titel}' von Kunden '{kundenName}' wurde von {authorName} ein neuer Kommentar erfasst.",
                    Typ = "Kommentar",
                    AufgabeId = aufgabe.AufgabeId,
                    KommentarId = kommentar.KommentarId,
                    LinkUrl = $"/Aufgaben/Details/{aufgabe.AufgabeId}",
                    EreignisSchluessel = $"comment-{kommentar.KommentarId}"
                });

                // Gleiche Sprache wie die Checkbox "Manager benachrichtigen".
                kommentarMessage += " Die verantwortlichen Manager wurden benachrichtigt.";
            }
            else if (!IsEmployeeOnly())
            {
                // Manager/Admin kommentiert: zugewiesene Mitarbeiter benachrichtigen,
                // damit der Kommentar nicht unbemerkt bleibt.
                var empfaenger = aufgabe.ZugewieseneBenutzer
                    .Select(u => (u.Id, Name: u.VollstaendigerName))
                    .ToList();
                if (aufgabe.ZugewiesenerBenutzer != null
                    && empfaenger.All(e => e.Id != aufgabe.ZugewiesenerBenutzer.Id))
                {
                    empfaenger.Add((aufgabe.ZugewiesenerBenutzer.Id, aufgabe.ZugewiesenerBenutzer.VollstaendigerName));
                }
                empfaenger = empfaenger.Where(e => e.Id != currentUserId).ToList();

                if (empfaenger.Count > 0)
                {
                    await _notificationService.NotifyUsersAsync(empfaenger.Select(e => e.Id), new NotificationCreateRequest
                    {
                        Titel = "Neuer Kommentar",
                        Nachricht = $"Zur Aufgabe '{aufgabe.Titel}' wurde ein neuer Kommentar erfasst.",
                        Typ = "Kommentar",
                        AufgabeId = aufgabe.AufgabeId,
                        KommentarId = kommentar.KommentarId,
                        LinkUrl = $"/Aufgaben/Details/{aufgabe.AufgabeId}",
                        EreignisSchluessel = $"comment-{kommentar.KommentarId}"
                    });

                    kommentarMessage += $" {string.Join(", ", empfaenger.Select(e => e.Name))} wurde benachrichtigt.";
                }
            }

            TempData["KommentarMessage"] = kommentarMessage;
            return RedirectToAction("Details", "Aufgaben", new { id = aufgabeId });
        }

        // GET: Kommentare/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var kommentar = await _context.Kommentare
                .Include(k => k.Aufgabe)
                    .ThenInclude(a => a!.ZugewieseneBenutzer)
                .FirstOrDefaultAsync(k => k.KommentarId == id);

            if (kommentar == null)
            {
                return NotFound();
            }

            if (kommentar.Aufgabe?.IsArchived == true)
            {
                return BadRequest("Archivierte Aufgaben sind nur lesbar.");
            }

            if (!CanManageComment(kommentar))
            {
                return Forbid();
            }

            var model = new KommentarEditViewModel
            {
                KommentarId = kommentar.KommentarId,
                AufgabeId = kommentar.AufgabeId,
                Inhalt = kommentar.Inhalt
            };

            return View(model);
        }

        // POST: Kommentare/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, KommentarEditViewModel model)
        {
            if (id != model.KommentarId)
            {
                return NotFound();
            }

            var kommentar = await _context.Kommentare
                .Include(k => k.Aufgabe)
                    .ThenInclude(a => a!.ZugewieseneBenutzer)
                .FirstOrDefaultAsync(k => k.KommentarId == id);

            if (kommentar == null)
            {
                return NotFound();
            }

            if (kommentar.Aufgabe?.IsArchived == true)
            {
                return BadRequest("Archivierte Aufgaben sind nur lesbar.");
            }

            if (!CanManageComment(kommentar))
            {
                return Forbid();
            }

            model.Inhalt = (model.Inhalt ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(model.Inhalt))
            {
                ModelState.AddModelError(nameof(model.Inhalt), "Bitte geben Sie einen Kommentar ein.");
            }

            if (!ModelState.IsValid)
            {
                model.AufgabeId = kommentar.AufgabeId;
                return View(model);
            }

            kommentar.Inhalt = model.Inhalt.Trim();
            await _context.SaveChangesAsync();

            return RedirectToAction("Details", "Aufgaben", new { id = kommentar.AufgabeId });
        }

        // GET: Kommentare/Delete/5
        public async Task<IActionResult> Delete(int id)
        {
            var kommentar = await _context.Kommentare
                .Include(k => k.Aufgabe)
                    .ThenInclude(a => a!.ZugewieseneBenutzer)
                .Include(k => k.Benutzer)
                .FirstOrDefaultAsync(k => k.KommentarId == id);

            if (kommentar == null)
            {
                return NotFound();
            }

            if (kommentar.Aufgabe?.IsArchived == true)
            {
                return BadRequest("Archivierte Aufgaben sind nur lesbar.");
            }

            if (!CanManageComment(kommentar))
            {
                return Forbid();
            }

            return View(kommentar);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        // POST: Kommentare/Delete/5
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var kommentar = await _context.Kommentare
                .Include(k => k.Aufgabe)
                    .ThenInclude(a => a!.ZugewieseneBenutzer)
                .FirstOrDefaultAsync(k => k.KommentarId == id);

            if (kommentar == null)
            {
                return RedirectToAction("Index", "Aufgaben");
            }

            if (kommentar.Aufgabe?.IsArchived == true)
            {
                return BadRequest("Archivierte Aufgaben sind nur lesbar.");
            }

            if (!CanManageComment(kommentar))
            {
                return Forbid();
            }

            var aufgabeId = kommentar.AufgabeId;
            _context.Kommentare.Remove(kommentar);
            await _context.SaveChangesAsync();

            return RedirectToAction("Details", "Aufgaben", new { id = aufgabeId });
        }

        // Hilfsmethode, um die Aufgabe mit allen relevanten Daten für die Details-Ansicht zu laden
        private async Task<Aufgabe?> LoadTaskForDetailsAsync(int aufgabeId)
        {
            return await _context.Aufgaben
                .Include(a => a.Kunde)
                .Include(a => a.ZugewiesenerBenutzer)
                .Include(a => a.ZugewieseneBenutzer)
                .Include(a => a.ErstelltVonBenutzer)
                .Include(a => a.Kommentare)
                    .ThenInclude(k => k.Benutzer)
                .FirstOrDefaultAsync(a => a.AufgabeId == aufgabeId);
        }

        // Die Methode bereitet alle Daten auf, die für das erneute Rendern der Aufgaben-Detailseite im Kommentar-Workflow benötigt werden.
        private AufgabeDetailsViewModel BuildDetailsViewModel(Aufgabe aufgabe, KommentarCreateViewModel? createModel = null)
        {
            var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
            ViewData["StatusOptionen"] = new SelectList(Aufgabe.GueltigeStatuswerte, aufgabe.Status);

            return new AufgabeDetailsViewModel
            {
                Aufgabe = aufgabe,
                NeuerKommentar = createModel ?? new KommentarCreateViewModel(),
                Kommentare = aufgabe.Kommentare
                    .OrderByDescending(k => k.Erstellungsdatum)
                    .Select(k => new KommentarListeItemViewModel
                    {
                        KommentarId = k.KommentarId,
                        Inhalt = k.Inhalt,
                        Erstellungsdatum = k.Erstellungsdatum,
                        AutorName = k.Benutzer?.VollstaendigerName ?? k.Benutzer?.Email ?? "Unbekannt",
                        AutorId = k.BenutzerId
                    })
                    .ToList(),
                CanManageComments = IsManagerOrAdmin(),
                CurrentUserId = currentUserId
            };
        }

        // Hilfsmethoden zur Berechtigungsprüfung
        private bool IsManagerOrAdmin()
        {
            return User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Manager);
        }

        // Prüft, ob der Benutzer ausschließlich die Rolle "Employee" hat (also weder Manager noch Admin ist)
        private bool IsEmployeeOnly()
        {
            return User.IsInRole(RoleNames.Employee) && !IsManagerOrAdmin();
        }

        // Prüft, ob der aktuelle Benutzer berechtigt ist, einen Kommentar zu einer Aufgabe hinzuzufügen (Manager/Admin oder zugewiesener Mitarbeiter)
        private bool CanCommentTask(Aufgabe aufgabe)
        {
            if (IsManagerOrAdmin())
            {
                return true;
            }

            if (!IsEmployeeOnly())
            {
                return false;
            }

            var currentUserId = _userManager.GetUserId(User);
            return !string.IsNullOrWhiteSpace(currentUserId)
                && (aufgabe.ZugewiesenerBenutzerId == currentUserId || aufgabe.ZugewieseneBenutzer.Any(u => u.Id == currentUserId));
        }

        // Prüft, ob der aktuelle Benutzer berechtigt ist, einen Kommentar zu bearbeiten oder zu löschen (Manager/Admin oder der Autor des Kommentars, der gleichzeitig zugewiesener Mitarbeiter der Aufgabe ist)
        private bool CanManageComment(Kommentar kommentar)
        {
            // Systemgenerierte Verlaufseinträge (Statuswechsel, Zeitkorrekturen) sind für
            // niemanden bearbeit- oder löschbar – der Verlauf bleibt revisionssicher.
            if (Kommentar.IstSystemInhalt(kommentar.Inhalt))
            {
                return false;
            }

            if (IsManagerOrAdmin())
            {
                return true;
            }

            if (!IsEmployeeOnly())
            {
                return false;
            }

            // Ein Mitarbeiter darf nur seine eigenen Kommentare bearbeiten/löschen, und nur wenn er gleichzeitig der zugewiesene Mitarbeiter der Aufgabe ist
            var currentUserId = _userManager.GetUserId(User);
            return !string.IsNullOrWhiteSpace(currentUserId)
                && kommentar.BenutzerId == currentUserId
                && (kommentar.Aufgabe?.ZugewiesenerBenutzerId == currentUserId
                    || (kommentar.Aufgabe?.ZugewieseneBenutzer.Any(u => u.Id == currentUserId) ?? false));
        }
    }
}
