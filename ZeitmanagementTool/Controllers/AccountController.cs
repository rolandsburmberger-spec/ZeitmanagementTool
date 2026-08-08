using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.ViewModels.Account;

namespace ZeitmanagementTool.Controllers
{
    // Verantwortlich für Anmeldung, Abmeldung und AccessDenied-Seite
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;

        public AccountController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager, ApplicationDbContext context)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _context = context;
        }

        // Zeigt die Login-Seite an. Optional kann eine ReturnUrl übergeben werden, um nach erfolgreichem Login zurück zur ursprünglichen Seite zu navigieren
        // [AllowAnonymous] erlaubt den Zugriff auf diese Action, auch wenn der Benutzer nicht eingeloggt ist. Wichtig für die Login-Seite, damit sie für alle erreichbar ist
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewData[nameof(returnUrl)] = returnUrl;
            return View(new LoginViewModel());
        }

        // Prüft Login inkl. Aktiv-Status des Benutzers
        // [HttpPost] kennzeichnet diese Action als POST-Methode, die auf Formulareinsendungen reagiert
        [HttpPost]
        [AllowAnonymous]
        // [ValidateAntiForgeryToken] schützt vor Cross-Site Request Forgery (CSRF)-Angriffen, indem es sicherstellt, dass die Anfrage von der eigenen Seite stammt
        [ValidateAntiForgeryToken]
        // string? returnUrl = null ermöglicht die Rückkehr zur ursprünglichen Seite nach erfolgreichem Login
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData[nameof(returnUrl)] = returnUrl;
            model.Email = (model.Email ?? string.Empty).Trim();

            // Überprüft, ob die übergebenen Anmeldedaten gültig sind (z.B. ob alle erforderlichen Felder ausgefüllt sind). Wenn nicht, wird die Login-Seite mit Fehlermeldungen erneut angezeigt
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Sucht den Benutzer anhand der eingegebenen E-Mail-Adresse. Wenn kein Benutzer gefunden wird oder der Benutzer nicht aktiv ist, wird eine Fehlermeldung angezeigt und die Login-Seite erneut geladen
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Ungültige Anmeldedaten.");
                return View(model);
            }

            if (!user.Aktiv)
            {
                ModelState.AddModelError(string.Empty, "Ihr Account wurde deaktiviert. Bitte melden Sie sich bei Ihrem zuständigen Admin.");
                return View(model);
            }

            // Versucht, den Benutzer mit dem eingegebenen Passwort anzumelden. Der Parameter lockoutOnFailure: true aktiviert den Brute-Force-Schutz:
            // Nach mehrfachen Fehlversuchen (Konfiguration in Program.cs) wird das Konto temporär gesperrt, um automatisierte Angriffe auf das Passwort zu erschweren.
            var result = await _signInManager.PasswordSignInAsync(user.UserName!, model.Passwort, model.RememberMe, lockoutOnFailure: true);
            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "Ihr Konto wurde aufgrund mehrfacher fehlgeschlagener Anmeldeversuche vorübergehend gesperrt. Bitte versuchen Sie es in einigen Minuten erneut.");
                return View(model);
            }

            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Ungültige Anmeldedaten.");
                return View(model);
            }

            // Zombie-Tracking erkennen: aktive Zeiterfassung aus vorheriger Session → als unterbrochen markieren
            var aufgabeTitel = await MarkActiveTrackingAsInterruptedAsync(user.Id);
            if (aufgabeTitel != null)
            {
                TempData["ZombieTracking"] = aufgabeTitel;
            }

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            var roles = await _userManager.GetRolesAsync(user);
            if (RoleNames.GetPrimaryRole(roles) == RoleNames.Employee)
            {
                return RedirectToAction("Index", "Aufgaben");
            }

            return RedirectToAction("Index", "Home");
        }

        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // Sucht eine aktive (nicht bereits unterbrochene) Zeiterfassung und markiert sie als unterbrochen.
        // Gibt den Aufgabentitel zurück, wenn eine Zeiterfassung gefunden und markiert wurde, sonst null.
        private async Task<string?> MarkActiveTrackingAsInterruptedAsync(string userId)
        {
            var aktive = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .FirstOrDefaultAsync(z => z.BenutzerId == userId && z.IstAktiv && !z.Endzeit.HasValue);

            if (aktive == null)
            {
                return null;
            }

            var now = DateTime.Now;

            if (aktive.IstPausiert && aktive.PauseStartzeit.HasValue)
            {
                var pauseSek = (int)Math.Max(0, (now - aktive.PauseStartzeit.Value).TotalSeconds);
                aktive.PauseGesamtSekunden += pauseSek;
                aktive.PauseGesamtMinuten = aktive.PauseGesamtSekunden / 60;
                aktive.IstPausiert = false;
                aktive.PauseStartzeit = null;
            }

            aktive.IstAktiv = false;
            aktive.IstUnterbrochen = true;
            aktive.UnterbrochenAm = now;
            aktive.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return aktive.Aufgabe?.Titel ?? "Aufgabe";
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            var userId = _userManager.GetUserId(User);
            if (!string.IsNullOrWhiteSpace(userId))
            {
                await MarkActiveTrackingAsInterruptedAsync(userId);
            }

            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }
    }
}
