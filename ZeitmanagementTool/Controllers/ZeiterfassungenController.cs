using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.Services;
using ZeitmanagementTool.ViewModels.Zeiterfassungen;

namespace ZeitmanagementTool.Controllers
{
    // Der Controller kapselt die komplette fachliche Logik der Zeiterfassung, inklusive Start/Pause/Stop,
    // Unterbrechungen, Berechtigungsprüfungen und der Synchronisierung abgeschlossener Zeiten in Tagesberichte.
    [Authorize]
    public class ZeiterfassungenController : Controller
    {
        private const string AutoTimeEntryPrefix = TagesberichtConstants.AutoTimeEntryPrefix;

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ZeiterfassungKonfliktService _konfliktService;

        public ZeiterfassungenController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, ZeiterfassungKonfliktService konfliktService)
        {
            _context = context;
            _userManager = userManager;
            _konfliktService = konfliktService;
        }

        // Zeigt die Zeiterfassungsübersicht. Mitarbeiter sehen nur eigene Einträge, Manager/Admins alle.
        public async Task<IActionResult> Index(string? filter)
        {
            var currentUserId = _userManager.GetUserId(User);
            var filterValue = filter?.Trim().ToLowerInvariant();

            var query = _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .Include(z => z.Benutzer)
                .AsQueryable();

            if (filterValue == "running")
            {
                query = query.Where(z => z.IstAktiv && !z.IstPausiert && !z.IstUnterbrochen);
                ViewData["AktiverFilter"] = "Laufende Zeiterfassungen";
            }

            if (IsEmployeeOnly())
            {
                query = query.Where(z => z.BenutzerId == currentUserId);
            }

            var items = await query
                .OrderByDescending(z => z.Startzeit)
                .Select(z => new ZeiterfassungIndexItemViewModel
                {
                    ZeiterfassungId = z.ZeiterfassungId,
                    AufgabeTitel = z.Aufgabe != null ? z.Aufgabe.Titel : "-",
                    BenutzerName = z.Benutzer != null ? z.Benutzer.VollstaendigerName : "-",
                    Datum = z.Startzeit.ToString("dd.MM.yyyy"),
                    Zeitfenster = z.Endzeit.HasValue
                        ? $"{z.Startzeit:HH:mm} - {z.Endzeit:HH:mm}"
                        : $"{z.Startzeit:HH:mm} - läuft",
                    Pause = FormatMinutes(z.PauseGesamtMinuten),
                    Netto = FormatMinutes(z.NettoMinuten),
                    NettoMinuten = z.NettoMinuten,
                    IstAktiv = z.IstAktiv,
                    IstPausiert = z.IstPausiert
                })
                .ToListAsync();

            return View(items);
        }

        // Detailansicht einer einzelnen Zeiterfassung inklusive Aufgabe, Benutzer und Tagesbericht.
        public async Task<IActionResult> Details(int id)
        {
            var zeiterfassung = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .Include(z => z.Benutzer)
                .Include(z => z.Tagesbericht)
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == id);

            if (zeiterfassung == null)
            {
                return NotFound();
            }

            if (!CanAccessTimeEntry(zeiterfassung))
            {
                return Forbid();
            }

            return View(zeiterfassung);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // Startet eine neue Zeiterfassung für eine Aufgabe.
        // Vor dem Start werden Rechte, aktive Zeiterfassungen und unterbrochene Einträge geprüft.
        public async Task<IActionResult> Start(int aufgabeId, bool discardInterrupted = false)
        {
            var aufgabe = await _context.Aufgaben
                .Include(a => a.ZugewieseneBenutzer)
                .Include(a => a.MitErsteller)
                .FirstOrDefaultAsync(a => a.AufgabeId == aufgabeId);

            if (aufgabe == null)
            {
                return NotFound();
            }

            if (!CanAccessTask(aufgabe))
            {
                return Forbid();
            }

            if (aufgabe.IsArchived)
            {
                TempData["TrackingError"] = "Archivierte Aufgaben sind nur lesbar.";
                return RedirectToAction("Details", "Aufgaben", new { id = aufgabeId });
            }

            if (string.Equals(aufgabe.Status, Aufgabe.StatusErledigt, StringComparison.OrdinalIgnoreCase))
            {
                TempData["TrackingError"] = "Für erledigte Aufgaben kann keine Zeiterfassung gestartet werden.";
                return RedirectToAction("Details", "Aufgaben", new { id = aufgabeId });
            }

            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return Forbid();
            }

            // Manager (ohne Admin-Rolle) dürfen nur bei selbst erstellten oder mitverwalteten Aufgaben starten.
            if (User.IsInRole(RoleNames.Manager) && !User.IsInRole(RoleNames.Admin))
            {
                var istErstellerOderMitErsteller = aufgabe.ErstelltVonBenutzerId == currentUserId
                    || aufgabe.MitErsteller.Any(u => u.Id == currentUserId);
                if (!istErstellerOderMitErsteller)
                {
                    TempData["TrackingError"] = "Sie können die Zeiterfassung nur für selbst erstellte oder mitverwaltete Aufgaben starten.";
                    return RedirectToAction("Details", "Aufgaben", new { id = aufgabeId });
                }
            }

            var activeEntry = await GetOtherActiveTrackingAsync(currentUserId);

            if (activeEntry != null)
            {
                if (activeEntry.AufgabeId == aufgabeId)
                {
                    TempData["TrackingMessage"] = "Für diese Aufgabe läuft bereits eine Zeiterfassung.";
                }
                else
                {
                    TempData["TrackingError"] = $"Es läuft bereits eine Zeiterfassung für die Aufgabe \u2018{activeEntry.Aufgabe?.Titel ?? "eine andere Aufgabe"}\u2019.";
                    TempData["TrackingErrorLinkAufgabeId"] = activeEntry.AufgabeId;
                    TempData["TrackingErrorLinkAufgabeTitel"] = activeEntry.Aufgabe?.Titel ?? "laufende Aufgabe";
                }

                return RedirectToAction("Details", "Aufgaben", new { id = aufgabeId });
            }

            var interruptedEntry = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.BenutzerId == currentUserId && z.IstUnterbrochen);

            if (interruptedEntry != null)
            {
                if (!discardInterrupted)
                {
                    TempData["TrackingError"] = $"Es gibt eine unterbrochene Zeiterfassung für '{interruptedEntry.Aufgabe?.Titel ?? "eine Aufgabe"}'. Bitte zuerst fortsetzen oder auflösen.";
                    return RedirectToAction("Details", "Aufgaben", new { id = aufgabeId });
                }

                await ResolveInterruptedTrackingAsync(interruptedEntry);
            }

            var now = DateTime.Now;
            var report = await GetOrCreateDailyReportAsync(now.Date, currentUserId);

            var entry = new Zeiterfassung
            {
                AufgabeId = aufgabeId,
                BenutzerId = currentUserId,
                TagesberichtId = report.Id,
                Startzeit = now,
                IstAktiv = true,
                IstPausiert = false,
                IstUnterbrochen = false,
                UnterbrochenAm = null,
                PauseGesamtMinuten = 0,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.Zeiterfassungen.Add(entry);
            await _context.SaveChangesAsync();

            TempData["TrackingMessage"] = "Zeiterfassung gestartet.";
            return RedirectToAction("Details", "Aufgaben", new { id = aufgabeId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // Setzt eine unterbrochene Zeiterfassung wieder auf aktiv.
        public async Task<IActionResult> ResumeInterrupted(int zeiterfassungId, string? returnUrl = null)
        {
            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return Forbid();
            }

            var interruptedEntry = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                    .ThenInclude(a => a!.ZugewieseneBenutzer)
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == zeiterfassungId && z.IstUnterbrochen);

            if (interruptedEntry == null)
            {
                TempData["TrackingError"] = "Keine unterbrochene Zeiterfassung gefunden.";
                return RedirectToAction("Index", "Aufgaben");
            }

            if (interruptedEntry.Aufgabe?.IsArchived == true)
            {
                TempData["TrackingError"] = "Archivierte Aufgaben sind nur lesbar.";
                return RedirectToAction("Details", "Aufgaben", new { id = interruptedEntry.AufgabeId });
            }

            if (!CanAccessTimeEntry(interruptedEntry) || interruptedEntry.Aufgabe == null || !CanAccessTask(interruptedEntry.Aufgabe))
            {
                return Forbid();
            }

            var otherActive = await GetOtherActiveTrackingAsync(currentUserId, zeiterfassungId);

            if (otherActive != null)
            {
                TempData["TrackingError"] = "Es läuft bereits eine andere aktive Zeiterfassung.";
                return RedirectToAction("Details", "Aufgaben", new { id = interruptedEntry.AufgabeId });
            }

            var abgezogeneMinuten = 0;
            if (interruptedEntry.UnterbrochenAm.HasValue)
            {
                var unterbrSek = (int)Math.Max(0, (DateTime.Now - interruptedEntry.UnterbrochenAm.Value).TotalSeconds);
                interruptedEntry.PauseGesamtSekunden += unterbrSek;
                interruptedEntry.PauseGesamtMinuten = (int)Math.Round(interruptedEntry.PauseGesamtSekunden / 60.0);
                abgezogeneMinuten = (int)Math.Round(unterbrSek / 60.0);
            }

            interruptedEntry.IstUnterbrochen = false;
            interruptedEntry.UnterbrochenAm = null;
            interruptedEntry.IstAktiv = true;
            interruptedEntry.IstPausiert = false;
            interruptedEntry.PauseStartzeit = null;
            interruptedEntry.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // Konkrete Zahl nennen, damit klar ist, welche der beiden Fortsetzen-Optionen gegriffen hat.
            TempData["TrackingMessage"] = $"Zeiterfassung fortgesetzt – die Unterbrechung ({FormatMinutes(abgezogeneMinuten)}) wurde als Pause abgezogen.";
            return RedirectToLocal(returnUrl, "Details", "Aufgaben", new { id = interruptedEntry.AufgabeId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // Setzt eine unterbrochene Zeiterfassung ohne Abzug der Unterbrechungszeit fort.
        // Die Unterbrechungsdauer zählt als Arbeitszeit (Brutto bleibt unverändert).
        public async Task<IActionResult> ResumeNormal(int zeiterfassungId, string? returnUrl = null)
        {
            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return Forbid();
            }

            var entry = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                    .ThenInclude(a => a!.ZugewieseneBenutzer)
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == zeiterfassungId && z.IstUnterbrochen);

            if (entry == null)
            {
                TempData["TrackingError"] = "Keine unterbrochene Zeiterfassung gefunden.";
                return RedirectToAction("Index", "Aufgaben");
            }

            if (entry.Aufgabe?.IsArchived == true)
            {
                TempData["TrackingError"] = "Archivierte Aufgaben sind nur lesbar.";
                return RedirectToAction("Details", "Aufgaben", new { id = entry.AufgabeId });
            }

            if (!CanAccessTimeEntry(entry) || entry.Aufgabe == null || !CanAccessTask(entry.Aufgabe))
            {
                return Forbid();
            }

            var otherActive = await GetOtherActiveTrackingAsync(currentUserId, zeiterfassungId);
            if (otherActive != null)
            {
                TempData["TrackingError"] = "Es läuft bereits eine andere aktive Zeiterfassung.";
                return RedirectToAction("Details", "Aufgaben", new { id = entry.AufgabeId });
            }

            entry.IstUnterbrochen = false;
            entry.UnterbrochenAm = null;
            entry.IstAktiv = true;
            entry.IstPausiert = false;
            entry.PauseStartzeit = null;
            entry.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["TrackingMessage"] = "Zeiterfassung normal fortgesetzt – die Unterbrechungszeit zählt als Arbeitszeit.";
            return RedirectToLocal(returnUrl, "Details", "Aufgaben", new { id = entry.AufgabeId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // Markiert eine laufende Zeiterfassung als unterbrochen (z. B. bei unerwartetem Verlassen der Seite).
        public async Task<IActionResult> MarkInterrupted(int zeiterfassungId)
        {
            var entry = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == zeiterfassungId);

            if (entry == null)
            {
                return Ok();
            }

            if (!CanAccessTimeEntry(entry))
            {
                return Forbid();
            }

            if (entry.Aufgabe?.IsArchived == true)
            {
                return Ok();
            }

            if (entry.IstAktiv)
            {
                entry.IstAktiv = false;
                entry.IstPausiert = false;
                entry.PauseStartzeit = null;
                entry.IstUnterbrochen = true;
                entry.UnterbrochenAm = DateTime.Now;
                entry.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            return Ok();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // Pausiert oder setzt eine aktive Zeiterfassung fort.
        // Beim Fortsetzen wird die seit PauseStartzeit vergangene Zeit zur Gesamtpause addiert.
        public async Task<IActionResult> Pause(int aufgabeId, string? returnUrl = null)
        {
            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return Forbid();
            }

            var entry = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.AufgabeId == aufgabeId && z.BenutzerId == currentUserId && z.IstAktiv);

            if (entry == null)
            {
                TempData["TrackingError"] = "Keine aktive Zeiterfassung für diese Aufgabe gefunden.";
                return RedirectToLocal(returnUrl, "Details", "Aufgaben", new { id = aufgabeId });
            }

            if (entry.Aufgabe?.IsArchived == true)
            {
                TempData["TrackingError"] = "Archivierte Aufgaben sind nur lesbar.";
                return RedirectToLocal(returnUrl, "Details", "Aufgaben", new { id = aufgabeId });
            }

            if (entry.IstPausiert)
            {
                if (entry.PauseStartzeit.HasValue)
                {
                    var pauseSek = (int)Math.Max(0, (DateTime.Now - entry.PauseStartzeit.Value).TotalSeconds);
                    entry.PauseGesamtSekunden += pauseSek;
                    entry.PauseGesamtMinuten = (int)Math.Round(entry.PauseGesamtSekunden / 60.0);
                }

                entry.IstPausiert = false;
                entry.PauseStartzeit = null;
                entry.IstUnterbrochen = false;
                entry.UnterbrochenAm = null;
                TempData["TrackingMessage"] = "Zeiterfassung fortgesetzt.";
            }
            else
            {
                entry.IstPausiert = true;
                entry.PauseStartzeit = DateTime.Now;
                entry.IstUnterbrochen = false;
                entry.UnterbrochenAm = null;
                TempData["TrackingMessage"] = "Zeiterfassung pausiert.";
            }

            entry.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return RedirectToLocal(returnUrl, "Details", "Aufgaben", new { id = aufgabeId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // Beendet eine aktive Zeiterfassung final und synchronisiert sie in den Tagesbericht.
        public async Task<IActionResult> Stop(int aufgabeId, string? returnUrl = null)
        {
            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return Forbid();
            }

            var entry = await _context.Zeiterfassungen
                .Include(z => z.Tagesbericht)
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.AufgabeId == aufgabeId && z.BenutzerId == currentUserId && z.IstAktiv);

            if (entry == null)
            {
                TempData["TrackingError"] = "Keine aktive Zeiterfassung für diese Aufgabe gefunden.";
                return RedirectToLocal(returnUrl, "Details", "Aufgaben", new { id = aufgabeId });
            }

            if (entry.Aufgabe?.IsArchived == true)
            {
                TempData["TrackingError"] = "Archivierte Aufgaben sind nur lesbar.";
                return RedirectToLocal(returnUrl, "Details", "Aufgaben", new { id = aufgabeId });
            }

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

            // Auch Buchungen unter einer Minute werden gespeichert (Tagesbericht rundet auf 1 Minute auf),
            // damit Start→Stop nie kommentarlos ins Leere läuft.
            var nettoSek = Math.Max(0, (int)(now - entry.Startzeit).TotalSeconds - entry.PauseGesamtSekunden);

            entry.Endzeit = now;
            entry.IstAktiv = false;
            entry.IstPausiert = false;
            entry.PauseStartzeit = null;
            entry.IstUnterbrochen = false;
            entry.UnterbrochenAm = null;
            entry.UpdatedAt = DateTime.UtcNow;

            await SyncTagesberichtEntryFromTrackingAsync(entry);

            await _context.SaveChangesAsync();

            // Gebuchte Dauer mitteilen, damit der Nutzer das Ergebnis nicht suchen muss.
            var gebuchteMinuten = Math.Max(1, (int)Math.Round(nettoSek / 60.0));
            TempData["TrackingMessage"] = nettoSek < 60
                ? "Zeiterfassung gestoppt – Buchung unter 1 Minute wurde auf 1 Minute aufgerundet."
                : $"Zeiterfassung gestoppt – {FormatMinutes(gebuchteMinuten)} gebucht und in den Tagesbericht übernommen.";
            return RedirectToLocal(returnUrl, "Details", "Aufgaben", new { id = aufgabeId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckConflict(int id, DateTime neuVon, DateTime neuBis)
        {
            var zeiterfassung = await _context.Zeiterfassungen
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == id);

            if (zeiterfassung == null)
            {
                return NotFound();
            }

            if (!CanAccessTimeEntry(zeiterfassung))
            {
                return Forbid();
            }

            var preview = await _konfliktService.PrueferAsync(zeiterfassung.BenutzerId, neuVon, neuBis, id);
            return Json(preview);
        }

        // Klassische Bearbeitungsansicht für eine Zeiterfassung.
        public async Task<IActionResult> Edit(int id)
        {
            var zeiterfassung = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == id);

            if (zeiterfassung == null)
            {
                return NotFound();
            }

            if (!CanAccessTimeEntry(zeiterfassung))
            {
                return Forbid();
            }

            if (zeiterfassung.Aufgabe?.IsArchived == true)
            {
                return BadRequest("Archivierte Aufgaben sind nur lesbar.");
            }

            var model = new ZeiterfassungEditViewModel
            {
                ZeiterfassungId = zeiterfassung.ZeiterfassungId,
                AufgabeId = zeiterfassung.AufgabeId,
                Startzeit = zeiterfassung.Startzeit,
                Endzeit = zeiterfassung.Endzeit,
                PauseGesamtMinuten = zeiterfassung.PauseGesamtMinuten,
                AufgabeTitel = zeiterfassung.Aufgabe?.Titel ?? string.Empty
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // Speichert Zeitänderungen direkt aus der Aufgabenmaske.
        // Uhrzeiten werden auf das Berichtdatum projiziert, damit keine falschen Datumssprünge entstehen.
        public async Task<IActionResult> UpdateFromTask(int zeiterfassungId, TimeSpan startZeit, TimeSpan? endZeit, int pauseGesamtMinuten)
        {
            var zeiterfassung = await _context.Zeiterfassungen
                .Include(z => z.Tagesbericht)
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == zeiterfassungId);

            if (zeiterfassung == null)
            {
                return NotFound();
            }

            if (!CanAccessTimeEntry(zeiterfassung))
            {
                return Forbid();
            }

            if (zeiterfassung.Aufgabe?.IsArchived == true)
            {
                TempData["TrackingError"] = "Archivierte Aufgaben sind nur lesbar.";
                return RedirectToAction("Details", "Aufgaben", new { id = zeiterfassung.AufgabeId });
            }

            if (!ModelState.IsValid)
            {
                TempData["TrackingError"] = "Bitte prüfen Sie die eingegebenen Zeitwerte.";
                return RedirectToAction("Details", "Aufgaben", new { id = zeiterfassung.AufgabeId });
            }

            if (pauseGesamtMinuten < 0 || pauseGesamtMinuten > 1440)
            {
                TempData["TrackingError"] = "Pause muss zwischen 0 und 1440 Minuten liegen.";
                return RedirectToAction("Details", "Aufgaben", new { id = zeiterfassung.AufgabeId });
            }

            var reportDate = zeiterfassung.Tagesbericht?.Datum.Date ?? zeiterfassung.Startzeit.Date;
            var newStart = reportDate.Add(startZeit);
            DateTime? newEnd = null;
            if (endZeit.HasValue)
            {
                newEnd = reportDate.Add(endZeit.Value);
                if (newEnd <= newStart)
                {
                    TempData["TrackingError"] = "Endzeit muss nach Startzeit liegen.";
                    return RedirectToAction("Details", "Aufgaben", new { id = zeiterfassung.AufgabeId });
                }

                // Kurzzeit-Regel (>= 60 Sekunden Netto) gilt einheitlich für manuelle und automatische Abschlusspfade.
                var nettoSek = Math.Max(0, (int)(newEnd.Value - newStart).TotalSeconds - pauseGesamtMinuten * 60);
                if (nettoSek < 60)
                {
                    TempData["TrackingError"] = "Die Nettozeit der Zeiterfassung muss mindestens 60 Sekunden betragen.";
                    return RedirectToAction("Details", "Aufgaben", new { id = zeiterfassung.AufgabeId });
                }
            }

            var shouldBeActive = !newEnd.HasValue;
            if (shouldBeActive)
            {
                var otherActive = await GetOtherActiveTrackingAsync(zeiterfassung.BenutzerId, zeiterfassung.ZeiterfassungId);
                if (otherActive != null)
                {
                    TempData["TrackingError"] = $"Es läuft bereits eine aktive Zeiterfassung für '{otherActive.Aufgabe?.Titel ?? "eine andere Aufgabe"}'.";
                    return RedirectToAction("Details", "Aufgaben", new { id = zeiterfassung.AufgabeId });
                }
            }

            var altStart = zeiterfassung.Startzeit;
            var altEnde = zeiterfassung.Endzeit;
            var altPause = zeiterfassung.PauseGesamtMinuten;

            zeiterfassung.Startzeit = newStart;
            zeiterfassung.Endzeit = newEnd;
            zeiterfassung.PauseGesamtMinuten = pauseGesamtMinuten;
            // Sekunden mitführen – sie sind die Rechenbasis für Netto- und Tagesbericht-Dauern.
            zeiterfassung.PauseGesamtSekunden = pauseGesamtMinuten * 60;
            zeiterfassung.IstAktiv = shouldBeActive;
            zeiterfassung.IstUnterbrochen = false;
            zeiterfassung.UnterbrochenAm = null;

            if (!zeiterfassung.IstAktiv)
            {
                zeiterfassung.IstPausiert = false;
                zeiterfassung.PauseStartzeit = null;
            }
            else if (!zeiterfassung.IstPausiert)
            {
                zeiterfassung.PauseStartzeit = null;
            }

            zeiterfassung.UpdatedAt = DateTime.UtcNow;

            ProtokolliereZeitkorrektur(zeiterfassung, altStart, altEnde, altPause);
            await SyncTagesberichtEntryFromTrackingAsync(zeiterfassung);
            await _context.SaveChangesAsync();

            TempData["TrackingMessage"] = "Zeiterfassung aktualisiert.";
            return RedirectToAction("Details", "Aufgaben", new { id = zeiterfassung.AufgabeId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // Speichert Änderungen aus der klassischen Edit-Maske inklusive Zeitvalidierung.
        public async Task<IActionResult> Edit(int id, ZeiterfassungEditViewModel model, bool konflikteBestaetigt = false)
        {
            if (id != model.ZeiterfassungId)
            {
                return NotFound();
            }

            var zeiterfassung = await _context.Zeiterfassungen
                .Include(z => z.Tagesbericht)
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == id);

            if (zeiterfassung == null)
            {
                return NotFound();
            }

            if (!CanAccessTimeEntry(zeiterfassung))
            {
                return Forbid();
            }

            if (zeiterfassung.Aufgabe?.IsArchived == true)
            {
                return BadRequest("Archivierte Aufgaben sind nur lesbar.");
            }

            if (model.Endzeit.HasValue && model.Endzeit <= model.Startzeit)
            {
                ModelState.AddModelError(nameof(model.Endzeit), "Endzeit muss nach der Startzeit liegen.");
            }

            // Kurzzeit-Regel (>= 60 Sekunden Netto) gilt einheitlich für manuelle und automatische Abschlusspfade.
            if (model.Endzeit.HasValue && model.Endzeit > model.Startzeit)
            {
                var nettoSekEdit = Math.Max(0, (int)(model.Endzeit.Value - model.Startzeit).TotalSeconds - model.PauseGesamtMinuten * 60);
                if (nettoSekEdit < 60)
                {
                    ModelState.AddModelError(nameof(model.Endzeit), "Die Nettozeit der Zeiterfassung muss mindestens 60 Sekunden betragen.");
                }
            }

            var shouldBeActive = !model.Endzeit.HasValue;
            if (shouldBeActive)
            {
                var otherActive = await GetOtherActiveTrackingAsync(zeiterfassung.BenutzerId, zeiterfassung.ZeiterfassungId);
                if (otherActive != null)
                {
                    ModelState.AddModelError(string.Empty, $"Es läuft bereits eine aktive Zeiterfassung für '{otherActive.Aufgabe?.Titel ?? "eine andere Aufgabe"}'.");
                }
            }

            if (!ModelState.IsValid)
            {
                model.AufgabeId = zeiterfassung.AufgabeId;
                return View(model);
            }

            if (model.Endzeit.HasValue)
            {
                var preview = await _konfliktService.PrueferAsync(zeiterfassung.BenutzerId, model.Startzeit, model.Endzeit.Value, id);

                if (!preview.IstSpeichernErlaubt)
                {
                    ModelState.AddModelError(string.Empty, preview.Fehlermeldung!);
                    model.AufgabeId = zeiterfassung.AufgabeId;
                    return View(model);
                }

                if (preview.HatKonflikt && !konflikteBestaetigt)
                {
                    ModelState.AddModelError(string.Empty, "Konflikte wurden nicht bestätigt.");
                    model.AufgabeId = zeiterfassung.AufgabeId;
                    return View(model);
                }

                if (preview.HatKonflikt)
                {
                    await _konfliktService.WendeKonflikteAnAsync(preview);
                }
            }

            var altStart = zeiterfassung.Startzeit;
            var altEnde = zeiterfassung.Endzeit;
            var altPause = zeiterfassung.PauseGesamtMinuten;

            zeiterfassung.Startzeit = model.Startzeit;
            zeiterfassung.Endzeit = model.Endzeit;
            zeiterfassung.PauseGesamtMinuten = model.PauseGesamtMinuten;
            // Sekunden mitführen – sie sind die Rechenbasis für Netto- und Tagesbericht-Dauern.
            zeiterfassung.PauseGesamtSekunden = model.PauseGesamtMinuten * 60;
            zeiterfassung.IstAktiv = shouldBeActive;
            zeiterfassung.IstPausiert = zeiterfassung.IstAktiv && zeiterfassung.IstPausiert;
            if (!zeiterfassung.IstAktiv || !zeiterfassung.IstPausiert)
            {
                zeiterfassung.PauseStartzeit = null;
            }
            zeiterfassung.IstUnterbrochen = false;
            zeiterfassung.UnterbrochenAm = null;
            zeiterfassung.UpdatedAt = DateTime.UtcNow;

            ProtokolliereZeitkorrektur(zeiterfassung, altStart, altEnde, altPause);
            await SyncTagesberichtEntryFromTrackingAsync(zeiterfassung);

            await _context.SaveChangesAsync();
            TempData["TrackingMessage"] = "Zeiterfassung aktualisiert.";
            return RedirectToAction("Details", "Aufgaben", new { id = zeiterfassung.AufgabeId });
        }

        // Hält Änderungen an gebuchten Zeiten als schreibgeschützten Verlaufseintrag fest
        // (wer, wann, alt → neu), damit Zeitkorrekturen nachvollziehbar bleiben.
        private void ProtokolliereZeitkorrektur(Zeiterfassung zeiterfassung, DateTime altStart, DateTime? altEnde, int altPause)
        {
            var unveraendert = altStart == zeiterfassung.Startzeit
                && altEnde == zeiterfassung.Endzeit
                && altPause == zeiterfassung.PauseGesamtMinuten;
            if (unveraendert)
            {
                return;
            }

            static string Beschreibe(DateTime start, DateTime? ende, int pause) =>
                $"{start:dd.MM.yyyy HH:mm}–{ende?.ToString("HH:mm") ?? "läuft"} (Pause {pause} Min.)";

            _context.Kommentare.Add(new Kommentar
            {
                AufgabeId = zeiterfassung.AufgabeId,
                BenutzerId = _userManager.GetUserId(User) ?? string.Empty,
                Inhalt = $"Zeitkorrektur: {Beschreibe(altStart, altEnde, altPause)} → {Beschreibe(zeiterfassung.Startzeit, zeiterfassung.Endzeit, zeiterfassung.PauseGesamtMinuten)}",
                Erstellungsdatum = DateTime.Now
            });
        }

        // Löschbestätigungsansicht für eine Zeiterfassung.
        public async Task<IActionResult> Delete(int id)
        {
            var zeiterfassung = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .Include(z => z.Benutzer)
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == id);

            if (zeiterfassung == null)
            {
                return NotFound();
            }

            if (!CanAccessTimeEntry(zeiterfassung))
            {
                return Forbid();
            }

            if (zeiterfassung.Aufgabe?.IsArchived == true)
            {
                return BadRequest("Archivierte Aufgaben sind nur lesbar.");
            }

            return View(zeiterfassung);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        // Löscht eine Zeiterfassung dauerhaft.
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var zeiterfassung = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.ZeiterfassungId == id);

            if (zeiterfassung == null)
            {
                return RedirectToAction(nameof(Index));
            }

            if (!CanAccessTimeEntry(zeiterfassung))
            {
                return Forbid();
            }

            if (zeiterfassung.Aufgabe?.IsArchived == true)
            {
                return BadRequest("Archivierte Aufgaben sind nur lesbar.");
            }

            var aufgabeId = zeiterfassung.AufgabeId;
            _context.Zeiterfassungen.Remove(zeiterfassung);
            await _context.SaveChangesAsync();

            return RedirectToAction("Details", "Aufgaben", new { id = aufgabeId });
        }

        // Liefert den Tagesbericht für ein Datum/User oder erstellt ihn bei Bedarf mit Werten aus dem Arbeitsprofil.
        private async Task<Tagesbericht> GetOrCreateDailyReportAsync(DateTime date, string userId)
        {
            var report = await _context.Tagesberichte
                .FirstOrDefaultAsync(t => t.UserId == userId && t.Datum.Date == date);

            if (report != null)
            {
                return report;
            }

            var user = await _userManager.FindByIdAsync(userId);
            var coreStart = user?.KernzeitStart ?? new TimeSpan(8, 0, 0);
            var coreEnd = user?.KernzeitEnde ?? new TimeSpan(16, 30, 0);
            var pause = Math.Max(30, user?.StandardPauseMinuten ?? 30);

            // Wie beim Öffnen über den Kalender gilt: An Nicht-Arbeitstagen laut Arbeitsprofil
            // (z. B. Samstag bei Mo-Fr) gibt es keine Sollzeit und keine vorbelegten Arbeitszeiten.
            // Erfasste Zeiten werden trotzdem gebucht, aber nichts wird "eingefordert".
            var istArbeitstag = IstArbeitstagLautProfil(user, date);

            report = new Tagesbericht
            {
                Datum = date,
                Tagesstatus = Tagesbericht.StatusArbeitstag,
                SollArbeitszeitMinuten = istArbeitstag ? 480 : 0,
                Startzeit = istArbeitstag ? coreStart : TimeSpan.Zero,
                Endzeit = istArbeitstag ? coreEnd : TimeSpan.Zero,
                PauseMinuten = istArbeitstag ? pause : 0,
                UserId = userId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.Tagesberichte.Add(report);
            await _context.SaveChangesAsync();
            return report;
        }

        // Ermittelt, ob das Datum laut Arbeitsprofil ein Arbeitstag ist.
        // Ohne gepflegtes Profil gilt aus Sicherheitsgründen Montag bis Freitag.
        private static bool IstArbeitstagLautProfil(ApplicationUser? user, DateTime date)
        {
            var hatProfil = user != null
                && (user.ArbeitetMontag || user.ArbeitetDienstag || user.ArbeitetMittwoch
                    || user.ArbeitetDonnerstag || user.ArbeitetFreitag || user.ArbeitetSamstag || user.ArbeitetSonntag);

            if (!hatProfil)
            {
                return date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday;
            }

            return date.DayOfWeek switch
            {
                DayOfWeek.Monday => user!.ArbeitetMontag,
                DayOfWeek.Tuesday => user!.ArbeitetDienstag,
                DayOfWeek.Wednesday => user!.ArbeitetMittwoch,
                DayOfWeek.Thursday => user!.ArbeitetDonnerstag,
                DayOfWeek.Friday => user!.ArbeitetFreitag,
                DayOfWeek.Saturday => user!.ArbeitetSamstag,
                DayOfWeek.Sunday => user!.ArbeitetSonntag,
                _ => false
            };
        }

        // Schließt eine unterbrochene Zeiterfassung fachlich sauber ab und synchronisiert sie in den Tagesbericht.
        // Kurzzeit-Einträge unter 60 Sekunden Netto-Dauer werden analog zum Stop-Pfad verworfen,
        // damit versehentlich gestartete Zeiterfassungen auch über Unterbrechungs-Abschlusspfade nicht in den Tagesbericht gelangen.
        private async Task ResolveInterruptedTrackingAsync(Zeiterfassung interruptedEntry)
        {
            if (!interruptedEntry.Endzeit.HasValue)
            {
                interruptedEntry.Endzeit = interruptedEntry.UnterbrochenAm ?? DateTime.Now;
            }

            var nettoSek = Math.Max(0, (int)(interruptedEntry.Endzeit.Value - interruptedEntry.Startzeit).TotalSeconds - interruptedEntry.PauseGesamtSekunden);
            if (nettoSek < 60)
            {
                _context.Zeiterfassungen.Remove(interruptedEntry);
                await _context.SaveChangesAsync();
                return;
            }

            interruptedEntry.IstAktiv = false;
            interruptedEntry.IstPausiert = false;
            interruptedEntry.PauseStartzeit = null;
            interruptedEntry.IstUnterbrochen = false;
            interruptedEntry.UpdatedAt = DateTime.UtcNow;

            await SyncTagesberichtEntryFromTrackingAsync(interruptedEntry);
            await _context.SaveChangesAsync();
        }

        // Erstellt oder aktualisiert den zugehörigen Auto-Time-Eintrag im Tagesbericht,
        // sobald eine Zeiterfassung beendet wurde.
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

            var customerId = await ResolveCustomerIdAsync(aufgabe);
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

            // Vorhandenen Auto-Time-Eintrag anhand des stabilen Markers ([AUTO-TIME] #<ZeiterfassungId> ) finden,
            // damit eine nachträgliche Umbenennung des Aufgabentitels nicht zu einem zusätzlichen Geister-Eintrag führt.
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
                // Titel auf den aktuellen Aufgabentitel nachziehen, damit der Tagesbericht stets den gültigen Namen zeigt.
                existing.Titel = markerTitle;
                existing.Beschreibung = description;
                existing.Von = tracking.Startzeit;
                existing.Bis = tracking.Endzeit.Value;
                existing.DauerMinuten = duration;
                existing.UpdatedAt = DateTime.UtcNow;
            }
        }

        // Baut einen stabilen technischen Titel für Auto-Time-Einträge.
        private static string BuildAutoTimeEntryTitle(int zeiterfassungId, string? taskTitle)
        {
            var title = string.IsNullOrWhiteSpace(taskTitle) ? "Aufgabe" : taskTitle.Trim();
            return $"{AutoTimeEntryPrefix} #{zeiterfassungId} {title}";
        }

        // Baut das stabile Präfix zum Wiederfinden eines Auto-Time-Eintrags unabhängig vom aktuellen Aufgabentitel.
        // Das abschließende Leerzeichen verhindert, dass "#42" versehentlich Einträge mit der ID "#420" trifft.
        private static string BuildAutoTimeEntryMarkerPrefix(int zeiterfassungId)
        {
            return $"{AutoTimeEntryPrefix} #{zeiterfassungId} ";
        }

        // Baut die Beschreibung für den automatisch erzeugten Tagesbericht-Eintrag auf.
        // Wenn Kommentare am gleichen Tag vorhanden sind, werden diese als Verlauf ergänzt.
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

        private static Task<int> ResolveCustomerIdAsync(Aufgabe aufgabe)
        {
            var id = aufgabe.KundeId.HasValue && aufgabe.KundeId.Value > 0
                ? aufgabe.KundeId.Value
                : 0;
            return Task.FromResult(id);
        }

        // Rollenprüfung für erweiterte Verwaltungsrechte.
        private bool IsManagerOrAdmin()
        {
            return User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Manager);
        }

        // Prüft, ob der Benutzer ausschließlich Mitarbeiterrechte besitzt.
        private bool IsEmployeeOnly()
        {
            return User.IsInRole(RoleNames.Employee) && !IsManagerOrAdmin();
        }

        // Objektbezogene Rechteprüfung für Aufgaben.
        // Mitarbeiter dürfen nur zugewiesene Aufgaben bearbeiten.
        private bool CanAccessTask(Aufgabe aufgabe)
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

        // Objektbezogene Rechteprüfung für Zeiterfassungen.
        // Mitarbeiter dürfen nur eigene Zeiterfassungen einsehen und ändern.
        private bool CanAccessTimeEntry(Zeiterfassung zeiterfassung)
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
            return !string.IsNullOrWhiteSpace(currentUserId) && zeiterfassung.BenutzerId == currentUserId;
        }

        private async Task<Zeiterfassung?> GetOtherActiveTrackingAsync(string userId, int? excludeZeiterfassungId = null)
        {
            return await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.BenutzerId == userId
                                          && z.IstAktiv
                                          && (!excludeZeiterfassungId.HasValue || z.ZeiterfassungId != excludeZeiterfassungId.Value));
        }

        // Formatiert Minutenwerte für die UI als HH:mm.
        // Einheitliches Dauerformat: unter einer Stunde "12 Min.", sonst "7:58 Std."
        private static string FormatMinutes(int minutes)
        {
            var safeMinutes = Math.Max(0, minutes);
            return safeMinutes < 60 ? $"{safeMinutes} Min." : $"{safeMinutes / 60}:{safeMinutes % 60:00} Std.";
        }

        // Leitet zur returnUrl zurück, wenn sie lokal und gültig ist, sonst zur Fallback-Action.
        private IActionResult RedirectToLocal(string? returnUrl, string action, string controller, object routeValues)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(action, controller, routeValues);
        }
    }
}
