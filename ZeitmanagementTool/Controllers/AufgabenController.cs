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
    // Controller für die Aufgabenverwaltung. Zugriff für Admins, Manager und Employees, aber mit unterschiedlichen Berechtigungen: Employees sehen nur ihre zugewiesenen Aufgaben, während Admins/Manager alle Aufgaben verwalten können.
    public class AufgabenController : Controller
    {
        // Präfixe technischer Tagesbericht-Einträge, die nicht im Aufgaben-Verlauf erscheinen sollen.
        private const string TagesberichtAutoBookingPrefix = "[AUTO-BOOKING]";
        private const string TagesberichtAutoStatusPrefix = "[AUTO-STATUS]";
        private const string TagesberichtSavedMarkerTitle = "[SYSTEM-SAVED]";

        // Dependency Injection für Datenbankkontext und UserManager, um auf Aufgaben und Benutzerdaten zuzugreifen.
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly INotificationService _notificationService;
        private readonly IAufgabenArchivService _aufgabenArchivService;
        private readonly ZeiterfassungAbschlussService _zeiterfassungAbschlussService;

        public AufgabenController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            INotificationService notificationService,
            IAufgabenArchivService aufgabenArchivService,
            ZeiterfassungAbschlussService zeiterfassungAbschlussService)
        {
            _context = context;
            _userManager = userManager;
            _notificationService = notificationService;
            _aufgabenArchivService = aufgabenArchivService;
            _zeiterfassungAbschlussService = zeiterfassungAbschlussService;
        }

        // Aktionen zum Anzeigen, Erstellen, Bearbeiten und Löschen von Aufgaben.
        public async Task<IActionResult> Index(string? filter, string? status, string? prioritaet, int? kundeId, string? mitarbeiterId, string? faelligkeitSort, string? suchbegriff)
        {
            var filterValue = filter?.Trim().ToLowerInvariant();
            var statusValue = status?.Trim();
            var prioritaetValue = prioritaet?.Trim();
            var mitarbeiterValue = mitarbeiterId?.Trim();
            var suchbegriffValue = suchbegriff?.Trim();
            var heute = DateTime.Today;
            // "prio" = Priorität, dann Fälligkeit (Standard); "asc"/"desc" = rein nach Fälligkeit.
            var faelligkeitSortValue = (faelligkeitSort?.Trim().ToLowerInvariant()) switch
            {
                "asc" => "asc",
                "desc" => "desc",
                _ => "prio"
            };

            // Basisabfrage inkl. Navigationen für Liste/Kartenansicht.
            var query = _context.Aufgaben
                .Include(a => a.Kunde)
                .Include(a => a.ZugewiesenerBenutzer)
                .Include(a => a.ZugewieseneBenutzer)
                .Include(a => a.ErstelltVonBenutzer)
                .Where(a => !a.IsArchived)
                .AsNoTracking()
                .AsQueryable();

            if (filterValue == "open")
            {
                query = query.Where(a => a.Status != Aufgabe.StatusFertig && a.Status != Aufgabe.StatusErledigt);
                ViewData["AktiverFilter"] = "Offene Aufgaben";
            }
            else if (filterValue == "overdue")
            {
                query = query.Where(a => a.Status != Aufgabe.StatusFertig
                                         && a.Status != Aufgabe.StatusErledigt
                                         && a.Faelligkeitsdatum.HasValue
                                         && a.Faelligkeitsdatum < heute);
                ViewData["AktiverFilter"] = "Überfällige Aufgaben";
            }

            if (!string.IsNullOrWhiteSpace(suchbegriffValue))
            {
                var suchbegriffNormalized = suchbegriffValue.ToLower();
                query = query.Where(a =>
                    (a.Titel ?? string.Empty).ToLower().Contains(suchbegriffNormalized)
                    || (a.Beschreibung ?? string.Empty).ToLower().Contains(suchbegriffNormalized)
                    || (a.Status ?? string.Empty).ToLower().Contains(suchbegriffNormalized)
                    || (a.Prioritaet ?? string.Empty).ToLower().Contains(suchbegriffNormalized)
                    || (a.Kunde != null && (a.Kunde.Name ?? string.Empty).ToLower().Contains(suchbegriffNormalized)));
            }

            ViewData["Suchbegriff"] = suchbegriffValue;
            ViewData["Filter"] = filterValue;

            // Employee sollen nur die eigenen (zugewiesenen) Aufgaben sehen.
            if (IsEmployeeOnly())
            {
                var userId = _userManager.GetUserId(User);
                query = query.Where(a => a.ZugewiesenerBenutzerId == userId || a.ZugewieseneBenutzer.Any(u => u.Id == userId));

                // Für Employee-Board nach Fälligkeit priorisieren.
                var employeeAufgaben = await query
                    .OrderBy(a => ((a.Prioritaet ?? string.Empty).ToLower() == "1" || (a.Prioritaet ?? string.Empty).ToLower() == "hoch")
                        ? 1
                        : ((a.Prioritaet ?? string.Empty).ToLower() == "3" || (a.Prioritaet ?? string.Empty).ToLower() == "niedrig")
                            ? 3
                            : 2)
                    .ThenBy(a => a.Faelligkeitsdatum ?? DateTime.MaxValue)
                    .ThenByDescending(a => a.Erstellungsdatum)
                    .ToListAsync();

                // Definierte Hauptspalten für die Board-Darstellung.
                var statusReihenfolge = new[]
                {
                    Aufgabe.StatusOffen,
                    Aufgabe.StatusInBearbeitung,
                    Aufgabe.StatusFertig,
                    Aufgabe.StatusErledigt
                };

                // Gruppen für die Board-Ansicht vorbereiten.
                var gruppen = new List<AufgabenStatusGruppeViewModel>();

                // Zuerst die definierten Status in der gewünschten Reihenfolge gruppieren, damit sie immer an erster Stelle stehen.
                foreach (var statusEintrag in statusReihenfolge)
                {
                    // Aufgaben für diesen Status filtern und in Kartenansicht umwandeln.
                    var karten = employeeAufgaben
                        .Where(a => string.Equals(a.Status, statusEintrag, StringComparison.OrdinalIgnoreCase))
                        .Select(ToKarte)
                        .ToList();

                    // Nur Gruppen mit Aufgaben anzeigen, damit leere Spalten vermieden werden.
                    gruppen.Add(new AufgabenStatusGruppeViewModel
                    {
                        Status = statusEintrag,
                        Aufgaben = karten
                    });
                }

                // Zusätzlich alle weiteren Status gruppieren und alphabetisch sortieren, damit auch untypische Status sichtbar sind, aber am Ende der Liste.
                var weitereStatus = employeeAufgaben
                    .Where(a => !statusReihenfolge.Contains(a.Status, StringComparer.OrdinalIgnoreCase))
                    .GroupBy(a => a.Status)
                    .OrderBy(g => g.Key);

                foreach (var gruppe in weitereStatus)
                {
                    gruppen.Add(new AufgabenStatusGruppeViewModel
                    {
                        Status = gruppe.Key,
                        Aufgaben = gruppe.Select(ToKarte).ToList()
                    });
                }

                var model = new AufgabenEmployeeUebersichtViewModel
                {
                    Gruppen = gruppen
                };

                return View("EmployeeIndex", model);
            }

            if (!string.IsNullOrWhiteSpace(statusValue))
            {
                var statusNormalized = statusValue.ToLower();
                query = query.Where(a => (a.Status ?? string.Empty).ToLower() == statusNormalized);
            }

            if (!string.IsNullOrWhiteSpace(prioritaetValue))
            {
                var prioritaetNormalized = prioritaetValue.ToLower();
                query = query.Where(a => (a.Prioritaet ?? string.Empty).ToLower() == prioritaetNormalized);
            }

            if (kundeId.HasValue)
            {
                query = query.Where(a => a.KundeId == kundeId.Value);
            }

            if (!string.IsNullOrWhiteSpace(mitarbeiterValue))
            {
                query = query.Where(a => a.ZugewiesenerBenutzerId == mitarbeiterValue || a.ZugewieseneBenutzer.Any(u => u.Id == mitarbeiterValue));
            }

            await PopulateAufgabenIndexFilterSelectionsAsync(statusValue, prioritaetValue, kundeId, mitarbeiterValue, faelligkeitSortValue);

            // Sortierung ehrlich zum Dropdown: "asc"/"desc" sortieren rein nach Fälligkeit,
            // "prio" (Standard) nach Priorität und innerhalb davon nach Fälligkeit.
            IOrderedQueryable<Aufgabe> sortedQuery;
            if (faelligkeitSortValue == "asc")
            {
                sortedQuery = query.OrderBy(a => a.Faelligkeitsdatum ?? DateTime.MaxValue);
            }
            else if (faelligkeitSortValue == "desc")
            {
                sortedQuery = query.OrderByDescending(a => a.Faelligkeitsdatum ?? DateTime.MinValue);
            }
            else
            {
                sortedQuery = query
                    .OrderBy(a => ((a.Prioritaet ?? string.Empty).ToLower() == "1" || (a.Prioritaet ?? string.Empty).ToLower() == "hoch")
                        ? 1
                        : ((a.Prioritaet ?? string.Empty).ToLower() == "3" || (a.Prioritaet ?? string.Empty).ToLower() == "niedrig")
                            ? 3
                            : 2)
                    .ThenBy(a => a.Faelligkeitsdatum ?? DateTime.MaxValue);
            }

            var aufgaben = await sortedQuery
                .ThenByDescending(a => a.Erstellungsdatum)
                .ThenBy(a => a.Titel)
                .ToListAsync();

            return View(aufgaben);
        }

        // Details-Ansicht zeigt alle Informationen zu einer Aufgabe. Zugriffsschutz: Employee nur bei eigener Aufgabe, Management immer.
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }
            // Aufgabe mit allen relevanten Navigationseigenschaften laden.
            var aufgabe = await _context.Aufgaben
                .Include(a => a.Kunde)
                .Include(a => a.ZugewiesenerBenutzer)
                .Include(a => a.ZugewieseneBenutzer)
                .Include(a => a.ErstelltVonBenutzer)
                .Include(a => a.MitErsteller)
                .Include(a => a.Zeiterfassungen)
                    .ThenInclude(z => z.Benutzer)
                .Include(a => a.Kommentare)
                    .ThenInclude(k => k.Benutzer)
                .FirstOrDefaultAsync(a => a.AufgabeId == id);

            if (aufgabe == null)
            {
                return NotFound();
            }

            if (!CanAccessTask(aufgabe))
            {
                return Forbid();
            }

            aufgabe.Status = Aufgabe.NormalisiereStatus(aufgabe.Status);

            var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
            // Manager (ohne Admin-Rolle) dürfen Zeiterfassung nur für selbst erstellte oder mitverwaltete Aufgaben starten.
            var isManagerOnly = User.IsInRole(RoleNames.Manager) && !User.IsInRole(RoleNames.Admin);
            var istErstellerOderMitErsteller = aufgabe.ErstelltVonBenutzerId == currentUserId
                || aufgabe.MitErsteller.Any(u => u.Id == currentUserId);
            var canTrackTime = User.IsInRole(RoleNames.Admin)
                || (isManagerOnly && istErstellerOderMitErsteller)
                || aufgabe.ZugewiesenerBenutzerId == currentUserId
                || aufgabe.ZugewieseneBenutzer.Any(u => u.Id == currentUserId);

            var interruptedTracking = string.IsNullOrWhiteSpace(currentUserId)
                ? null
                : await _context.Zeiterfassungen
                    .Include(z => z.Aufgabe)
                    .Where(z => z.BenutzerId == currentUserId && z.IstUnterbrochen)
                    .OrderByDescending(z => z.UnterbrochenAm ?? z.UpdatedAt)
                    .FirstOrDefaultAsync();

            var visibleTimeEntries = IsEmployeeOnly()
                ? aufgabe.Zeiterfassungen.Where(z => z.BenutzerId == currentUserId)
                : aufgabe.Zeiterfassungen.AsEnumerable();

            var activeOwnTrackingOnTask = aufgabe.Zeiterfassungen
                .OrderByDescending(z => z.Startzeit)
                .FirstOrDefault(z => z.BenutzerId == currentUserId && z.IstAktiv);

            // Manuelle Tagesbericht-Einträge zu dieser Aufgabe (technische Marker und Auto-Einträge ausblenden).
            var tageseintragQuery = _context.TagesberichtEintraege
                .Include(e => e.Tagesbericht)
                    .ThenInclude(t => t!.User)
                .Where(e => e.AufgabeId == aufgabe.AufgabeId
                            && !e.Titel.StartsWith(TagesberichtAutoBookingPrefix)
                            && !e.Titel.StartsWith(TagesberichtAutoStatusPrefix)
                            // Auto-Einträge aus der Zeiterfassung ausblenden – die Zeiterfassung selbst
                            // steht bereits im Verlauf, sonst erscheint jede Buchung doppelt.
                            && !e.Titel.StartsWith(TagesberichtConstants.AutoTimeEntryPrefix)
                            && e.Titel != TagesberichtSavedMarkerTitle);

            if (IsEmployeeOnly())
            {
                tageseintragQuery = tageseintragQuery.Where(e => e.Tagesbericht!.UserId == currentUserId);
            }

            var tageseintragEntities = await tageseintragQuery
                .OrderByDescending(e => e.Bis)
                .ToListAsync();

            var tageseintraege = tageseintragEntities
                .Select(e => new AufgabeTageseintragItemViewModel
                {
                    EintragId = e.Id,
                    TagesberichtId = e.TagesberichtId,
                    Datum = e.Tagesbericht?.Datum ?? e.Von.Date,
                    Von = e.Von,
                    Bis = e.Bis,
                    DauerMinuten = e.DauerMinuten,
                    Beschreibung = e.Beschreibung,
                    BenutzerName = e.Tagesbericht?.User?.VollstaendigerName
                        ?? e.Tagesbericht?.User?.Email
                        ?? "Unbekannt",
                    BenutzerId = e.Tagesbericht?.UserId ?? string.Empty
                })
                .ToList();

            var model = new AufgabeDetailsViewModel
            {
                Aufgabe = aufgabe,
                NeuerKommentar = new KommentarCreateViewModel(),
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
                Zeiterfassungen = visibleTimeEntries
                    .OrderByDescending(z => z.Startzeit)
                    .Select(z => new AufgabeZeiterfassungItemViewModel
                    {
                        ZeiterfassungId = z.ZeiterfassungId,
                        BenutzerId = z.BenutzerId,
                        BenutzerName = z.Benutzer?.VollstaendigerName ?? z.Benutzer?.Email ?? "Unbekannt",
                        Startzeit = z.Startzeit,
                        Endzeit = z.Endzeit,
                        PauseGesamtMinuten = z.PauseGesamtMinuten,
                        PauseGesamtSekunden = z.PauseGesamtSekunden,
                        NettoMinuten = z.NettoMinuten,
                        TagesberichtId = z.TagesberichtId,
                        IstAktiv = z.IstAktiv,
                        IstPausiert = z.IstPausiert,
                        IstUnterbrochen = z.IstUnterbrochen,
                        UnterbrochenAm = z.UnterbrochenAm,
                        PauseStartzeit = z.PauseStartzeit
                    })
                    .ToList(),
                Tageseintraege = tageseintraege,
                CanManageComments = IsManagerOrAdmin(),
                CanTrackTime = canTrackTime,
                CurrentUserId = currentUserId,
                HasActiveTrackingOnTask = activeOwnTrackingOnTask != null,
                IsActiveTrackingPaused = activeOwnTrackingOnTask?.IstPausiert == true,
                HasInterruptedTracking = interruptedTracking != null && interruptedTracking.AufgabeId != aufgabe.AufgabeId,
                InterruptedTrackingId = interruptedTracking?.ZeiterfassungId,
                InterruptedTaskId = interruptedTracking?.AufgabeId,
                InterruptedTaskTitle = interruptedTracking?.Aufgabe?.Titel ?? string.Empty,
                InterruptedAt = interruptedTracking?.UnterbrochenAm
            };

            // Status-Optionen für Dropdown in Details-Ansicht bereitstellen, damit Statusänderung direkt hier möglich ist.
            var statusOptionen = GetAllowedStatusOptions(aufgabe);
            ViewData["StatusOptionen"] = new SelectList(statusOptionen, model.Aufgabe.Status);
            return View(model);
        }

        // Create-Ansicht: Nur Management bzw. Admin darf Aufgaben anlegen. Status wird serverseitig auf "Offen" gesetzt, damit keine ungültigen Werte übermittelt werden können.
        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
        public async Task<IActionResult> Create()
        {
            // Select-Listen für Kunde, Mitarbeiter und Status vorbereiten. Status wird auf "Offen" gesetzt, damit es im Dropdown direkt ausgewählt ist.
            await PopulateSelectionsAsync();
            return View(new Aufgabe
            {
                Status = Aufgabe.StatusOffen,
                Prioritaet = "Mittel"
            });
        }

        [HttpPost]
        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
        [ValidateAntiForgeryToken]
        // POST: Aufgaben/Create - Verarbeitet die Formulardaten zur Erstellung einer neuen Aufgabe. Status wird serverseitig validiert, um ungültige Werte zu verhindern.
        public async Task<IActionResult> Create(Aufgabe model, List<string>? selectedBenutzerIds, List<string>? selectedManagerIds)
        {
            NormalizeTaskInput(model);
            ValidateTaskInput(model);
            await ValidateKundeAsync(model);

            // Status wird nicht aus dem Formular übernommen, sondern serverseitig auf "Offen" gesetzt, um ungültige Werte zu verhindern. Trotzdem wird geprüft, falls doch manipuliert wurde.
            model.Status = Aufgabe.NormalisiereStatus(model.Status);
            if (!Aufgabe.IstGueltigerStatus(model.Status))
            {
                ModelState.AddModelError(nameof(model.Status), "Ungültiger Status.");
            }

            // Plausibilität: Neue Aufgaben dürfen nicht in der Vergangenheit fällig sein.
            // Beim Bearbeiten bestehender Aufgaben bleibt ein altes Datum bewusst erlaubt.
            if (model.Faelligkeitsdatum.HasValue && model.Faelligkeitsdatum.Value.Date < DateTime.Today)
            {
                ModelState.AddModelError(nameof(model.Faelligkeitsdatum), "Das Fälligkeitsdatum darf nicht in der Vergangenheit liegen.");
            }

            if (!ModelState.IsValid)
            {
                // Bei Fehlern Select-Listen erneut füllen, damit sie im Formular nicht leer sind.
                await PopulateSelectionsAsync(model, selectedBenutzerIds, selectedManagerIds);
                return View(model);
            }

            // Neues Aufgaben-Entity erstellen und mit Daten aus dem Modell füllen. Erstellungsdatum und Ersteller werden serverseitig gesetzt, um Manipulation zu verhindern.
            var aufgabe = new Aufgabe
            {
                Titel = model.Titel,
                Beschreibung = model.Beschreibung,
                Prioritaet = model.Prioritaet,
                Status = Aufgabe.NormalisiereStatus(model.Status),
                Erstellungsdatum = DateTime.Now,
                ErstelltVonBenutzerId = _userManager.GetUserId(User),
                Faelligkeitsdatum = model.Faelligkeitsdatum,
                KundeId = model.KundeId
            };

            var validSelectedIds = await GetValidEmployeeIdsAsync(selectedBenutzerIds);
            aufgabe.ZugewiesenerBenutzerId = validSelectedIds.FirstOrDefault();
            if (aufgabe.IstErledigtStatus())
            {
                aufgabe.ErledigtAm = DateTime.UtcNow;
            }

            foreach (var benutzerId in validSelectedIds)
            {
                var benutzer = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == benutzerId);
                if (benutzer != null)
                {
                    aufgabe.ZugewieseneBenutzer.Add(benutzer);
                }
            }

            var validManagerIds = await GetValidManagerIdsAsync(selectedManagerIds);
            foreach (var managerId in validManagerIds)
            {
                var manager = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == managerId);
                if (manager != null)
                {
                    aufgabe.MitErsteller.Add(manager);
                }
            }

            _context.Aufgaben.Add(aufgabe);
            // Änderungen in der Datenbank speichern, damit die neue Aufgabe angelegt wird. Es wird geprüft, ob die Aufgabe tatsächlich angelegt wurde, um Fehler zu vermeiden, falls z.B. die Datenbankverbindung fehlschlägt.
            await _context.SaveChangesAsync();

            if (validSelectedIds.Count > 0)
            {
                await _notificationService.NotifyUsersAsync(validSelectedIds, new NotificationCreateRequest
                {
                    Titel = "Neue Aufgabenzuweisung",
                    Nachricht = $"Dir wurde die Aufgabe '{aufgabe.Titel}' zugewiesen.",
                    Typ = "Zuweisung",
                    AufgabeId = aufgabe.AufgabeId,
                    LinkUrl = $"/Aufgaben/Details/{aufgabe.AufgabeId}",
                    EreignisSchluessel = $"task-assignment-create-{aufgabe.AufgabeId}"
                });
            }

            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
        // Edit-Ansicht: Nur Management darf Aufgaben bearbeiten. Status wird serverseitig validiert, um ungültige Werte zu verhindern.
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            // Aufgabe mit allen relevanten Navigationseigenschaften laden, damit sie in der Edit-Ansicht verfügbar sind.
            var aufgabe = await _context.Aufgaben
                .Include(a => a.ZugewieseneBenutzer)
                .Include(a => a.MitErsteller)
                .FirstOrDefaultAsync(a => a.AufgabeId == id);
            if (aufgabe == null)
            {
                return NotFound();
            }

            if (aufgabe.IsArchived)
            {
                return BadRequest("Archivierte Aufgaben können nicht geändert werden.");
            }

            // Select-Listen für Kunde, Mitarbeiter und Status vorbereiten, damit sie im Edit-Formular verfügbar sind.
            var selectedIds = aufgabe.ZugewieseneBenutzer.Select(u => u.Id).ToList();
            if (selectedIds.Count == 0 && !string.IsNullOrWhiteSpace(aufgabe.ZugewiesenerBenutzerId))
            {
                selectedIds.Add(aufgabe.ZugewiesenerBenutzerId);
            }

            var selectedManagerIds = aufgabe.MitErsteller.Select(u => u.Id).ToList();

            await PopulateSelectionsAsync(aufgabe, selectedIds, selectedManagerIds);
            return View(aufgabe);
        }

        [HttpPost]
        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
        [ValidateAntiForgeryToken]
        // POST: Aufgaben/Edit - Verarbeitet die Formulardaten zur Bearbeitung einer Aufgabe. Status wird serverseitig validiert, um ungültige Werte zu verhindern. Es wird gezielt nur die bearbeitbaren Felder aktualisiert, um unbeabsichtigte Änderungen zu vermeiden.
        public async Task<IActionResult> Edit(int id, Aufgabe model, List<string>? selectedBenutzerIds, List<string>? selectedManagerIds)
        {
            if (id != model.AufgabeId)
            {
                return NotFound();
            }

            NormalizeTaskInput(model);
            ValidateTaskInput(model);
            await ValidateKundeAsync(model);

            // Status wird nicht direkt aus dem Formular übernommen, sondern serverseitig validiert, um ungültige Werte zu verhindern. Trotzdem wird geprüft, falls doch manipuliert wurde.
            model.Status = Aufgabe.NormalisiereStatus(model.Status);
            if (!Aufgabe.IstGueltigerStatus(model.Status))
            {
                ModelState.AddModelError(nameof(model.Status), "Ungültiger Status.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateSelectionsAsync(model, selectedBenutzerIds, selectedManagerIds);
                return View(model);
            }

            var aufgabe = await _context.Aufgaben
                .Include(a => a.ZugewieseneBenutzer)
                .Include(a => a.MitErsteller)
                .FirstOrDefaultAsync(a => a.AufgabeId == id);
            if (aufgabe == null)
            {
                return NotFound();
            }

            if (aufgabe.IsArchived)
            {
                return BadRequest("Archivierte Aufgaben können nicht geändert werden.");
            }

            aufgabe.Status = Aufgabe.NormalisiereStatus(aufgabe.Status);

            var previousAssignedIds = aufgabe.ZugewieseneBenutzer.Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(aufgabe.ZugewiesenerBenutzerId))
            {
                previousAssignedIds.Add(aufgabe.ZugewiesenerBenutzerId);
            }

            var oldStatus = aufgabe.Status;
            // Nur die bearbeitbaren Felder aktualisieren, damit unbeabsichtigte Änderungen (z.B. Erstellungsdatum, Ersteller) vermieden werden.
            aufgabe.Titel = model.Titel;
            aufgabe.Beschreibung = model.Beschreibung;
            aufgabe.Prioritaet = model.Prioritaet;
            aufgabe.Status = model.Status;
            aufgabe.Faelligkeitsdatum = model.Faelligkeitsdatum;
            aufgabe.KundeId = model.KundeId;

            var validSelectedIds = await GetValidEmployeeIdsAsync(selectedBenutzerIds);
            aufgabe.ZugewiesenerBenutzerId = validSelectedIds.FirstOrDefault();

            aufgabe.ZugewieseneBenutzer.Clear();
            foreach (var benutzerId in validSelectedIds)
            {
                var benutzer = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == benutzerId);
                if (benutzer != null)
                {
                    aufgabe.ZugewieseneBenutzer.Add(benutzer);
                }
            }

            var validManagerIds = await GetValidManagerIdsAsync(selectedManagerIds);
            aufgabe.MitErsteller.Clear();
            foreach (var managerId in validManagerIds)
            {
                var manager = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == managerId);
                if (manager != null)
                {
                    aufgabe.MitErsteller.Add(manager);
                }
            }

            var isNowCompleted = aufgabe.IstErledigtStatus();
            var wasCompleted = string.Equals(oldStatus, Aufgabe.StatusFertig, StringComparison.OrdinalIgnoreCase)
                               || string.Equals(oldStatus, Aufgabe.StatusErledigt, StringComparison.OrdinalIgnoreCase);
            if (isNowCompleted && !wasCompleted)
            {
                aufgabe.ErledigtAm = DateTime.UtcNow;
            }
            else if (!isNowCompleted)
            {
                aufgabe.ErledigtAm = null;
            }

            await _context.SaveChangesAsync();

            // Wenn die Aufgabe über Edit gerade abgeschlossen wurde, dürfen Zeiterfassungen nicht weiterlaufen.
            if (isNowCompleted && !wasCompleted)
            {
                await _zeiterfassungAbschlussService.StopActiveTrackingsForAufgabeAsync(aufgabe.AufgabeId);
            }

            var newlyAssignedIds = validSelectedIds
                .Where(idValue => !previousAssignedIds.Contains(idValue))
                .ToList();

            if (newlyAssignedIds.Count > 0)
            {
                await _notificationService.NotifyUsersAsync(newlyAssignedIds, new NotificationCreateRequest
                {
                    Titel = "Neue Aufgabenzuweisung",
                    Nachricht = $"Dir wurde die Aufgabe '{aufgabe.Titel}' neu zugewiesen.",
                    Typ = "Zuweisung",
                    AufgabeId = aufgabe.AufgabeId,
                    LinkUrl = $"/Aufgaben/Details/{aufgabe.AufgabeId}",
                    EreignisSchluessel = $"task-assignment-edit-{aufgabe.AufgabeId}-{DateTime.UtcNow:yyyyMMddHHmmss}"
                });
            }

            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
        // Bestätigungsseite vor dem Archivieren – einheitlicher Weg aus Liste und Detailansicht.
        // Route heißt bewusst "Archivieren" (nicht "Delete"), weil fachlich archiviert und nicht gelöscht wird.
        public async Task<IActionResult> Archivieren(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var aufgabe = await _context.Aufgaben
                .Include(a => a.Kunde)
                .Include(a => a.ZugewiesenerBenutzer)
                .Include(a => a.ZugewieseneBenutzer)
                .Include(a => a.ErstelltVonBenutzer)
                .FirstOrDefaultAsync(a => a.AufgabeId == id);

            if (aufgabe == null)
            {
                return NotFound();
            }

            return View(aufgabe);
        }

        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager},{RoleNames.Employee}")]
        public async Task<IActionResult> Archiv(string? status, int? kundeId, string? archivedSort)
        {
            var statusValue = status?.Trim();
            var archivedSortValue = string.Equals(archivedSort, "asc", StringComparison.OrdinalIgnoreCase)
                ? "asc"
                : "desc";

            var query = _context.Aufgaben
                .Include(a => a.Kunde)
                .Include(a => a.ZugewiesenerBenutzer)
                .Include(a => a.ZugewieseneBenutzer)
                .Where(a => a.IsArchived)
                .AsNoTracking()
                .AsQueryable();

            if (IsEmployeeOnly())
            {
                var userId = _userManager.GetUserId(User);
                query = query.Where(a => a.ZugewiesenerBenutzerId == userId || a.ZugewieseneBenutzer.Any(u => u.Id == userId));
            }

            if (!string.IsNullOrWhiteSpace(statusValue))
            {
                var statusNormalized = statusValue.ToLower();
                query = query.Where(a => (a.Status ?? string.Empty).ToLower() == statusNormalized);
            }

            if (kundeId.HasValue)
            {
                query = query.Where(a => a.KundeId == kundeId.Value);
            }

            await PopulateAufgabenArchivFilterSelectionsAsync(statusValue, kundeId, archivedSortValue);

            var sortedQuery = archivedSortValue == "asc"
                ? query.OrderBy(a => a.ArchivedAt ?? DateTime.MaxValue)
                : query.OrderByDescending(a => a.ArchivedAt ?? DateTime.MinValue);

            var model = await sortedQuery
                .ThenBy(a => a.Titel)
                .ToListAsync();

            return View(model);
        }

        private async Task PopulateAufgabenIndexFilterSelectionsAsync(string? status, string? prioritaet, int? kundeId, string? mitarbeiterId, string? faelligkeitSort)
        {
            var statusOptionen = Aufgabe.GueltigeStatuswerte
                .Select(s => new SelectListItem(s, s))
                .ToList();
            ViewData["StatusFilterOptionen"] = new SelectList(statusOptionen, "Value", "Text", status);

            var prioritaetsOptionen = new List<SelectListItem>
            {
                new("Hoch", "Hoch"),
                new("Mittel", "Mittel"),
                new("Niedrig", "Niedrig")
            };
            ViewData["PrioritaetFilterOptionen"] = new SelectList(prioritaetsOptionen, "Value", "Text", prioritaet);

            // Im Aktive-Aufgaben-Filter werden nur nicht archivierte Kunden gezeigt, die zudem mindestens eine aktive Aufgabe haben.
            // So tauchen weder archivierte Kunden noch Kunden ohne aktive Aufgaben (ergibt keine Treffer) im Dropdown auf.
            var kunden = await _context.Kunden
                .Where(k => !k.IsArchived && k.Aufgaben.Any(a => !a.IsArchived))
                .OrderBy(k => k.Name)
                .Select(k => new SelectListItem(k.Name, k.Id.ToString()))
                .ToListAsync();
            ViewData["KundeFilterOptionen"] = new SelectList(kunden, "Value", "Text", kundeId?.ToString());

            var mitarbeiter = await GetEmployeeSelectionAsync();
            ViewData["MitarbeiterFilterOptionen"] = new SelectList(mitarbeiter, "Value", "Text", mitarbeiterId);

            var sortOptionen = new List<SelectListItem>
            {
                new("Priorität, dann Fälligkeit", "prio"),
                new("Fälligkeit aufsteigend", "asc"),
                new("Fälligkeit absteigend", "desc")
            };
            ViewData["FaelligkeitSortOptionen"] = new SelectList(sortOptionen, "Value", "Text", faelligkeitSort ?? "prio");
        }

        private async Task PopulateAufgabenArchivFilterSelectionsAsync(string? status, int? kundeId, string? archivedSort)
        {
            var statusOptionen = Aufgabe.GueltigeStatuswerte
                .Select(s => new SelectListItem(s, s))
                .ToList();
            ViewData["ArchivStatusFilterOptionen"] = new SelectList(statusOptionen, "Value", "Text", status);

            var kunden = await _context.Kunden
                .OrderBy(k => k.Name)
                .Select(k => new SelectListItem(k.Name, k.Id.ToString()))
                .ToListAsync();
            ViewData["ArchivKundeFilterOptionen"] = new SelectList(kunden, "Value", "Text", kundeId?.ToString());

            var sortOptionen = new List<SelectListItem>
            {
                new("Archiviert am absteigend", "desc"),
                new("Archiviert am aufsteigend", "asc")
            };
            ViewData["ArchivSortOptionen"] = new SelectList(sortOptionen, "Value", "Text", archivedSort ?? "desc");
        }

        [HttpPost]
        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Archivieren(int id)
        {
            var titel = await _context.Aufgaben
                .Where(a => a.AufgabeId == id)
                .Select(a => a.Titel)
                .FirstOrDefaultAsync();

            var success = await _aufgabenArchivService.ArchiveTaskAsync(id);
            if (success)
            {
                TempData["AufgabeMessage"] = $"Aufgabe '{titel}' wurde archiviert.";
                // Ermöglicht den "Rückgängig"-Link in der Erfolgsmeldung der Liste.
                TempData["AufgabeUndoId"] = id;
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restore(int id, string? redirectTo = null)
        {
            await _aufgabenArchivService.RestoreTaskAsync(id);
            var titel = await _context.Aufgaben
                .Where(a => a.AufgabeId == id)
                .Select(a => a.Titel)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrEmpty(titel))
            {
                TempData["AufgabeMessage"] = $"Aufgabe '{titel}' wurde wiederhergestellt.";
            }

            // Beim "Rückgängig" aus der aktiven Liste dort bleiben, sonst zurück ins Archiv.
            return string.Equals(redirectTo, "Index", StringComparison.OrdinalIgnoreCase)
                ? RedirectToAction(nameof(Index))
                : RedirectToAction(nameof(Archiv));
        }

        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager},{RoleNames.Employee}")]
        // Status-Änderung: Alle Rollen dürfen den Status einer Aufgabe ändern, aber Employees nur bei eigenen Aufgaben. Es wird eine separate Ansicht für die Statusänderung verwendet, um den Fokus auf diesen wichtigen Aspekt zu legen und die Benutzerführung zu verbessern.
        public async Task<IActionResult> Status(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            // Aufgabe mit allen relevanten Navigationseigenschaften laden, damit sie in der Status-Änderungsansicht angezeigt werden können.
            var aufgabe = await _context.Aufgaben
                .Include(a => a.ZugewieseneBenutzer)
                .FirstOrDefaultAsync(a => a.AufgabeId == id);
            if (aufgabe == null)
            {
                return NotFound();
            }

            if (aufgabe.IsArchived)
            {
                return BadRequest("Archivierte Aufgaben können nicht geändert werden.");
            }

            // Zugriffsschutz: Employee nur bei eigener Aufgabe, Management immer.
            if (!CanAccessTask(aufgabe))
            {
                return Forbid();
            }

            aufgabe.Status = Aufgabe.NormalisiereStatus(aufgabe.Status);

            var statusOptionen = GetAllowedStatusOptions(aufgabe);
            if (statusOptionen.Count == 0)
            {
                return Forbid();
            }

            // Status-Optionen für Dropdown bereitstellen, damit nur gültige Status ausgewählt werden können.
            ViewData["StatusOptionen"] = new SelectList(statusOptionen, aufgabe.Status);

            var model = new AufgabeStatusUpdateViewModel
            {
                AufgabeId = aufgabe.AufgabeId,
                Titel = aufgabe.Titel,
                Status = aufgabe.Status
            };

            return View(model);
        }

        [HttpPost]
        [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Manager},{RoleNames.Employee}")]
        [ValidateAntiForgeryToken]
        // POST: Aufgaben/Status - Verarbeitet die Formulardaten zur Änderung des Status einer Aufgabe. Es wird geprüft, ob die Aufgabe noch existiert, um Fehler zu vermeiden, falls sie gelöscht wurde. Es wird auch geprüft, ob der neue Status gültig ist, um ungültige Werte zu verhindern.
        public async Task<IActionResult> Status(AufgabeStatusUpdateViewModel model)
        {
            var aufgabe = await _context.Aufgaben
                .Include(a => a.ZugewieseneBenutzer)
                .FirstOrDefaultAsync(a => a.AufgabeId == model.AufgabeId);
            if (aufgabe == null)
            {
                return NotFound();
            }

            if (aufgabe.IsArchived)
            {
                return BadRequest("Archivierte Aufgaben können nicht geändert werden.");
            }

            if (!CanAccessTask(aufgabe))
            {
                return Forbid();
            }

            // Platzhalter "– Status ändern auf … –" ausgewählt gelassen: kein Wechsel.
            // Wichtig VOR NormalisiereStatus, weil ein leerer Wert sonst zu "Offen" würde.
            if (string.IsNullOrWhiteSpace(model.Status))
            {
                TempData["StatusMessage"] = "Kein neuer Status ausgewählt – der Status bleibt unverändert.";
                return RedirectToAction(nameof(Details), new { id = aufgabe.AufgabeId });
            }

            aufgabe.Status = Aufgabe.NormalisiereStatus(aufgabe.Status);
            model.Status = Aufgabe.NormalisiereStatus(model.Status);

            // Nur definierte Status erlauben.
            if (!Aufgabe.IstGueltigerStatus(model.Status))
            {
                ModelState.AddModelError(nameof(model.Status), "Ungültiger Status.");
            }

            if (!KannStatuswechsel(aufgabe.Status, model.Status))
            {
                ModelState.AddModelError(nameof(model.Status), "Der Statuswechsel ist für deine Rolle nicht erlaubt.");
            }

            if (!ModelState.IsValid)
            {
                // Bei Fehler Dropdown erneut setzen, sonst ist es leer.
                ViewData["StatusOptionen"] = new SelectList(GetAllowedStatusOptions(aufgabe), model.Status);
                return View(model);
            }

            var oldStatus = aufgabe.Status;
            aufgabe.Status = model.Status;

            var statusGeaendert = !string.Equals(oldStatus, model.Status, StringComparison.OrdinalIgnoreCase);
            if (statusGeaendert)
            {
                // Statuswechsel im Aufgabenverlauf festhalten (gleiche Timeline wie Kommentare)
                // und dem Nutzer bestätigen – vorher passierte beides nicht.
                _context.Kommentare.Add(new Kommentar
                {
                    AufgabeId = aufgabe.AufgabeId,
                    BenutzerId = _userManager.GetUserId(User) ?? string.Empty,
                    Inhalt = $"Status geändert: {oldStatus} → {model.Status}",
                    Erstellungsdatum = DateTime.Now
                });
                TempData["StatusMessage"] = $"Status auf '{model.Status}' geändert.";
            }
            else
            {
                TempData["StatusMessage"] = $"Status ist unverändert '{model.Status}'.";
            }

            var isNowCompleted = aufgabe.IstErledigtStatus();
            var wasCompleted = string.Equals(oldStatus, Aufgabe.StatusFertig, StringComparison.OrdinalIgnoreCase)
                               || string.Equals(oldStatus, Aufgabe.StatusErledigt, StringComparison.OrdinalIgnoreCase);

            if (isNowCompleted && !wasCompleted)
            {
                aufgabe.ErledigtAm = DateTime.UtcNow;
            }
            else if (!isNowCompleted)
            {
                aufgabe.ErledigtAm = null;
            }

            await _context.SaveChangesAsync();

            // Wenn die Aufgabe gerade abgeschlossen wurde, dürfen Zeiterfassungen nicht weiterlaufen.
            // Aktive Stoppuhren werden beendet und in den Tagesbericht synchronisiert.
            if (isNowCompleted && !wasCompleted)
            {
                await _zeiterfassungAbschlussService.StopActiveTrackingsForAufgabeAsync(aufgabe.AufgabeId);
            }

            if (IsEmployeeOnly() && !string.Equals(oldStatus, model.Status, StringComparison.OrdinalIgnoreCase))
            {
                await _notificationService.NotifyTaskCreatorAndAdminsAsync(aufgabe.ErstelltVonBenutzerId, new NotificationCreateRequest
                {
                    Titel = "Statusänderung durch Mitarbeiter",
                    Nachricht = $"Aufgabe '{aufgabe.Titel}': {oldStatus} → {model.Status}.",
                    Typ = "Statuswechsel",
                    AufgabeId = aufgabe.AufgabeId,
                    LinkUrl = $"/Aufgaben/Details/{aufgabe.AufgabeId}",
                    EreignisSchluessel = $"status-change-{aufgabe.AufgabeId}-{DateTime.UtcNow:yyyyMMddHHmmssfff}"
                });
            }

            return RedirectToAction(nameof(Details), new { id = aufgabe.AufgabeId });
        }

        // Hilfsmethoden für Zugriffsschutz und Datenvorbereitung.
        private bool IsManagerOrAdmin()
        {
            return User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Manager);
        }

        private bool IsEmployeeOnly()
        {
            return User.IsInRole(RoleNames.Employee) && !IsManagerOrAdmin();
        }

        // Zugriffsschutz: Employee nur zugewiesene Aufgabe, Management alle.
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

        // Select-Listen für Kunde, Mitarbeiter und Status vorbereiten. Bei Bearbeitung wird die aktuelle Auswahl übergeben, damit sie im Dropdown vorausgewählt ist.
        private async Task PopulateSelectionsAsync(
            Aufgabe? aufgabe = null,
            IReadOnlyCollection<string>? selectedBenutzerIds = null,
            IReadOnlyCollection<string>? selectedManagerIds = null)
        {
            ViewData["KundeId"] = new SelectList(_context.Kunden.Where(k => !k.IsArchived).OrderBy(k => k.Name), "Id", "Name", aufgabe?.KundeId);

            var employees = await GetEmployeeSelectionAsync();
            ViewData["ZugewiesenerBenutzerId"] = new SelectList(employees, "Value", "Text", aufgabe?.ZugewiesenerBenutzerId);
            ViewData["ZugewieseneBenutzerIds"] = new MultiSelectList(employees, "Value", "Text", selectedBenutzerIds ?? []);

            var manager = await GetManagerSelectionAsync();
            ViewData["MitErstellerIds"] = new MultiSelectList(manager, "Value", "Text", selectedManagerIds ?? []);

            var selectedStatus = Aufgabe.NormalisiereStatus(aufgabe?.Status ?? Aufgabe.StatusOffen);
            ViewData["StatusOptionen"] = new SelectList(Aufgabe.GueltigeStatuswerte, selectedStatus);
        }

        private async Task<List<string>> GetValidEmployeeIdsAsync(IEnumerable<string>? selectedBenutzerIds)
        {
            var selectedIds = selectedBenutzerIds?
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList() ?? [];

            if (selectedIds.Count == 0)
            {
                return [];
            }

            var users = await _userManager.Users
                .Where(u => selectedIds.Contains(u.Id) && u.Aktiv)
                .ToListAsync();

            var result = new List<string>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                if (RoleNames.GetPrimaryRole(roles) == RoleNames.Employee)
                {
                    result.Add(user.Id);
                }
            }

            return result;
        }

        // Lädt alle aktiven Benutzer, filtert nur Employees heraus und bereitet sie für die SelectList vor. Sortierung nach Nachname, Vorname für bessere Übersicht.
        private async Task<List<SelectListItem>> GetEmployeeSelectionAsync()
        {
            // Nur aktive Benutzer laden und sortieren.
            var users = await _userManager.Users
                .Where(u => u.Aktiv)
                .OrderBy(u => u.Nachname)
                .ThenBy(u => u.Vorname)
                .ToListAsync();

            var result = new List<SelectListItem>();

            // Nur Benutzer mit primärer Rolle "Employee" in die Auswahl aufnehmen, damit Manager/Admins nicht versehentlich zugewiesen werden können.
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                // In der Zuweisungsliste nur Employee anzeigen.
                if (RoleNames.GetPrimaryRole(roles) != RoleNames.Employee)
                {
                    continue;
                }

                // Nur der Name – die E-Mail-Adresse ist Zeilenrauschen in der Auswahl.
                result.Add(new SelectListItem(user.VollstaendigerName, user.Id));
            }

            return result;
        }

        // Lädt aktive Manager als Auswahlliste für Mit-Ersteller. Der aktuelle Benutzer wird ausgeschlossen,
        // weil er bereits als Haupt-Ersteller gespeichert wird.
        private async Task<List<SelectListItem>> GetManagerSelectionAsync()
        {
            var currentUserId = _userManager.GetUserId(User);

            var users = await _userManager.Users
                .Where(u => u.Aktiv && u.Id != currentUserId)
                .OrderBy(u => u.Nachname)
                .ThenBy(u => u.Vorname)
                .ToListAsync();

            var result = new List<SelectListItem>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                if (RoleNames.GetPrimaryRole(roles) != RoleNames.Manager)
                {
                    continue;
                }

                // Nur der Name – die E-Mail-Adresse ist Zeilenrauschen in der Auswahl.
                result.Add(new SelectListItem(user.VollstaendigerName, user.Id));
            }

            return result;
        }

        // Validiert übermittelte Manager-IDs gegen aktive Benutzer mit Manager-Primärrolle.
        // Der aktuelle Benutzer wird ausgeschlossen, da er bereits Haupt-Ersteller ist.
        private async Task<List<string>> GetValidManagerIdsAsync(IEnumerable<string>? selectedManagerIds)
        {
            var selectedIds = selectedManagerIds?
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList() ?? [];

            if (selectedIds.Count == 0)
            {
                return [];
            }

            var currentUserId = _userManager.GetUserId(User);

            var users = await _userManager.Users
                .Where(u => selectedIds.Contains(u.Id) && u.Aktiv && u.Id != currentUserId)
                .ToListAsync();

            var result = new List<string>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                if (RoleNames.GetPrimaryRole(roles) == RoleNames.Manager)
                {
                    result.Add(user.Id);
                }
            }

            return result;
        }

        // Konvertiert eine Aufgabe in die Kartenansicht für die Board-Darstellung. Kürzt die Beschreibung auf 130 Zeichen, um eine übersichtliche Darstellung zu gewährleisten.
        private static AufgabenKarteViewModel ToKarte(Aufgabe aufgabe)
        {
            return new AufgabenKarteViewModel
            {
                AufgabeId = aufgabe.AufgabeId,
                Titel = aufgabe.Titel,
                BeschreibungKurz = Kurztext(aufgabe.Beschreibung, 130),
                Prioritaet = aufgabe.Prioritaet,
                Faelligkeitsdatum = aufgabe.Faelligkeitsdatum
            };
        }

        // Kürzt einen Text auf eine bestimmte Länge und fügt "…" hinzu, wenn er zu lang ist. Bei leerem oder nur aus Leerzeichen bestehendem Text wird eine Standardmeldung zurückgegeben.
        private static string Kurztext(string? text, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "Keine Beschreibung vorhanden.";
            }

            if (text.Length <= maxLength)
            {
                return text;
            }

            return $"{text[..maxLength].TrimEnd()}…";
        }

        // Liefert die möglichen ZIEL-Status (ohne den aktuellen Status selbst).
        // Der aktuelle Status wird in der UI separat als Badge angezeigt.
        private IReadOnlyList<string> GetAllowedStatusOptions(Aufgabe aufgabe)
        {
            var currentStatus = Aufgabe.NormalisiereStatus(aufgabe.Status);

            if (IsManagerOrAdmin())
            {
                return Aufgabe.GueltigeStatuswerte
                    .Where(s => !string.Equals(s, currentStatus, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (!IsEmployeeOnly())
            {
                return [];
            }

            return currentStatus switch
            {
                Aufgabe.StatusOffen => [Aufgabe.StatusInBearbeitung],
                // Rückweg auf "Offen" erlaubt, damit ein versehentlicher Wechsel korrigierbar ist.
                Aufgabe.StatusInBearbeitung => [Aufgabe.StatusOffen, Aufgabe.StatusFertig],
                Aufgabe.StatusFertig => [Aufgabe.StatusInBearbeitung],
                _ => []
            };
        }

        private bool KannStatuswechsel(string aktuellerStatus, string neuerStatus)
        {
            var current = Aufgabe.NormalisiereStatus(aktuellerStatus);
            var next = Aufgabe.NormalisiereStatus(neuerStatus);

            if (string.Equals(current, next, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (IsManagerOrAdmin())
            {
                return Aufgabe.IstGueltigerStatus(next);
            }

            if (!IsEmployeeOnly())
            {
                return false;
            }

            return current switch
            {
                Aufgabe.StatusOffen => next == Aufgabe.StatusInBearbeitung,
                // Rückweg auf "Offen" erlaubt, damit ein versehentlicher Wechsel korrigierbar ist.
                Aufgabe.StatusInBearbeitung => next == Aufgabe.StatusFertig || next == Aufgabe.StatusOffen,
                Aufgabe.StatusFertig => next == Aufgabe.StatusInBearbeitung,
                _ => false
            };
        }

        private static void NormalizeTaskInput(Aufgabe model)
        {
            model.Titel = (model.Titel ?? string.Empty).Trim();
            model.Beschreibung = (model.Beschreibung ?? string.Empty).Trim();
            model.Prioritaet = (model.Prioritaet ?? string.Empty).Trim();
            model.Status = (model.Status ?? string.Empty).Trim();
        }

        private void ValidateTaskInput(Aufgabe model)
        {
            if (string.IsNullOrWhiteSpace(model.Titel))
            {
                ModelState.AddModelError(nameof(model.Titel), "Bitte geben Sie einen Titel ein.");
            }

            if (string.IsNullOrWhiteSpace(model.Prioritaet))
            {
                ModelState.AddModelError(nameof(model.Prioritaet), "Bitte wählen Sie eine Priorität aus.");
            }

        }

        // Prüft, dass ein Kunde ausgewählt wurde und dass dieser existiert sowie nicht archiviert ist. Kein Fallback auf Kunde Nr. 1 mehr.
        private async Task ValidateKundeAsync(Aufgabe model)
        {
            if (!model.KundeId.HasValue)
            {
                if (!ModelState.ContainsKey(nameof(model.KundeId)) || ModelState[nameof(model.KundeId)]!.Errors.Count == 0)
                {
                    ModelState.AddModelError(nameof(model.KundeId), "Bitte einen Kunden auswählen.");
                }
                return;
            }

            var kundeExistiert = await _context.Kunden
                .AnyAsync(k => k.Id == model.KundeId.Value && !k.IsArchived);
            if (!kundeExistiert)
            {
                ModelState.AddModelError(nameof(model.KundeId), "Der ausgewählte Kunde ist ungültig.");
            }
        }
    }
}