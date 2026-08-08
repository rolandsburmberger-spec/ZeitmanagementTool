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
    }
}
