using System.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.Services;
using ZeitmanagementTool.ViewModels.Home;

namespace ZeitmanagementTool.Controllers
{
    // Start-/Basiscontroller für Home, Privacy und zentrale Fehlerseite.
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly INotificationService _notificationService;

        public HomeController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            INotificationService notificationService)
        {
            _context = context;
            _userManager = userManager;
            _notificationService = notificationService;
        }

        public async Task<IActionResult> Index()
        {
            if (!(User.Identity?.IsAuthenticated ?? false))
            {
                return RedirectToAction("Login", "Account", new { returnUrl = Url.Action("Index", "Home") });
            }

            var istEmployeeOnly = User.IsInRole(RoleNames.Employee)
                                  && !User.IsInRole(RoleNames.Admin)
                                  && !User.IsInRole(RoleNames.Manager);

            if (istEmployeeOnly)
            {
                return RedirectToAction("Index", "Aufgaben");
            }

            var istAdminOderManager = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Manager);
            var model = new HomeIndexViewModel
            {
                IstAdminOderManager = istAdminOderManager
            };

            if (!istAdminOderManager)
            {
                return View(model);
            }

            var heute = DateTime.Today;
            var offeneAufgabenQuery = _context.Aufgaben.Where(a =>
                !a.IsArchived
                && a.Status != Aufgabe.StatusFertig
                && a.Status != Aufgabe.StatusErledigt);

            var offeneAufgaben = await offeneAufgabenQuery.CountAsync();
            var ueberfaelligeAufgaben = await offeneAufgabenQuery.CountAsync(a =>
                a.Faelligkeitsdatum.HasValue && a.Faelligkeitsdatum < heute);

            var userId = _userManager.GetUserId(User);
            var letzteBenachrichtigungen = new List<HomeBenachrichtigungEintragViewModel>();

            // "Meine Zeit"-Kachel: erfasste Minuten heute und in der laufenden Woche (ab Montag)
            // sowie die zuletzt erfasste Aufgabe als schneller Einstieg in die Zeiterfassung.
            var erfassteMinutenHeute = 0;
            var erfassteMinutenWoche = 0;
            int? letzteAufgabeId = null;
            string? letzteAufgabeTitel = null;

            if (!string.IsNullOrWhiteSpace(userId))
            {
                // Gebuchte Zeit aus den eigenen Tagesbericht-Einträgen; technische Marker
                // ([SYSTEM-SAVED], [AUTO-STATUS]) und Auffüll-Buchungen ([AUTO-BOOKING]) zählen nicht.
                var wochenStart = heute.AddDays(-(((int)heute.DayOfWeek + 6) % 7));
                var eintraege = await _context.TagesberichtEintraege
                    .Where(e => e.Tagesbericht!.UserId == userId
                                && e.Von >= wochenStart
                                && !e.Titel.StartsWith("[SYSTEM-SAVED]")
                                && !e.Titel.StartsWith("[AUTO-STATUS]")
                                && !e.Titel.StartsWith("[AUTO-BOOKING]"))
                    .Select(e => new { e.Von, e.DauerMinuten })
                    .ToListAsync();
                erfassteMinutenHeute = eintraege.Where(e => e.Von.Date == heute).Sum(e => e.DauerMinuten);
                erfassteMinutenWoche = eintraege.Sum(e => e.DauerMinuten);

                var letzteZeiterfassung = await _context.Zeiterfassungen
                    .Include(z => z.Aufgabe)
                    .Where(z => z.BenutzerId == userId
                                && z.Aufgabe != null
                                && !z.Aufgabe.IsArchived
                                && z.Aufgabe.Status != Aufgabe.StatusErledigt)
                    .OrderByDescending(z => z.Startzeit)
                    .FirstOrDefaultAsync();
                letzteAufgabeId = letzteZeiterfassung?.AufgabeId;
                letzteAufgabeTitel = letzteZeiterfassung?.Aufgabe?.Titel;

                // Fallback: Ohne eigene Zeiterfassung die neueste offene Aufgabe anbieten,
                // damit der Einstieg in die Zeiterfassung immer einen Klick entfernt ist.
                if (letzteAufgabeId == null)
                {
                    var neuesteOffene = await offeneAufgabenQuery
                        .OrderByDescending(a => a.Erstellungsdatum)
                        .Select(a => new { a.AufgabeId, a.Titel })
                        .FirstOrDefaultAsync();
                    letzteAufgabeId = neuesteOffene?.AufgabeId;
                    letzteAufgabeTitel = neuesteOffene?.Titel;
                }
            }

            if (!string.IsNullOrWhiteSpace(userId))
            {
                var notifications = await _notificationService.GetLatestForUserAsync(userId, 5);
                letzteBenachrichtigungen = notifications
                    .Select(n => new HomeBenachrichtigungEintragViewModel
                    {
                        Id = n.Id,
                        Titel = n.Titel,
                        Nachricht = n.Nachricht,
                        LinkUrl = n.LinkUrl,
                        ErstelltAm = n.ErstelltAm,
                        Gelesen = n.Gelesen
                    })
                    .ToList();
            }

            model = new HomeIndexViewModel
            {
                IstAdminOderManager = true,
                OffeneAufgaben = offeneAufgaben,
                UeberfaelligeAufgaben = ueberfaelligeAufgaben,
                ErfassteMinutenHeute = erfassteMinutenHeute,
                ErfassteMinutenWoche = erfassteMinutenWoche,
                LetzteAufgabeId = letzteAufgabeId,
                LetzteAufgabeTitel = letzteAufgabeTitel,
                LetzteBenachrichtigungen = letzteBenachrichtigungen
            };

            return View(model);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        // Fehlerseite, die aufgerufen wird, wenn eine Ausnahme auftritt. Zeigt die RequestId an, um die Fehlersuche zu erleichtern und verwendet ResponseCache-Attribute, um sicherzustellen, dass die Seite nicht zwischengespeichert wird.
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        // Eigene Seite für HTTP-Statusfehler (v. a. 404), damit der Nutzer Navigation
        // und Timer-Widget behält statt auf der Browser-Fehlerseite zu landen.
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Fehlerstatus(int code)
        {
            ViewData["FehlerCode"] = code;
            return View();
        }
    }
}
