using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.ViewModels.Benutzerverwaltung;

namespace ZeitmanagementTool.Controllers
{
    // Nur Admins dürfen auf diesen Controller zugreifen, da hier sensible Benutzerverwaltungsfunktionen bereitgestellt werden.
    [Authorize(Roles = RoleNames.Admin)]
    // Admin-Bereich für Benutzerpflege inkl. Rollen- und Passwortverwaltung.
    public class BenutzerverwaltungController : Controller
    {
        // UserManager für Benutzerverwaltung (z.B. Benutzer suchen, erstellen, aktualisieren, löschen, Rollen zuweisen). Alle Benutzerinformationen werden über Identity verwaltet, daher wird UserManager als zentrale Schnittstelle verwendet.
        private readonly UserManager<ApplicationUser> _userManager;

        // Konstruktor, der den UserManager über Dependency Injection erhält. Dieser Service wird in Program.cs konfiguriert und bereitgestellt.
        public BenutzerverwaltungController(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            // Benutzer aus Identity laden und für die Listenansicht in ViewModel mappen.
            var users = _userManager.Users.ToList();
            var model = new List<BenutzerIndexViewModel>(users.Count);

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                model.Add(new BenutzerIndexViewModel
                {
                    Id = user.Id,
                    Email = user.Email ?? string.Empty,
                    Vorname = user.Vorname,
                    Nachname = user.Nachname,
                    Aktiv = user.Aktiv,
                    // Primärrolle wird aus ggf. mehreren Rollen abgeleitet.
                    Rolle = RoleNames.GetPrimaryRole(roles)
                });
            }

            return View(model.OrderBy(m => m.Nachname).ThenBy(m => m.Vorname));
        }

        // Details-Ansicht zeigt alle relevanten Informationen eines Benutzers inkl. aller zugewiesenen Rollen. Hier werden auch die erweiterten Stammdaten wie Vorname, Nachname und Aktiv-Status angezeigt.
        public async Task<IActionResult> Details(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new BenutzerDetailsViewModel
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                VollstaendigerName = user.VollstaendigerName,
                Aktiv = user.Aktiv,
                Rollen = roles.OrderBy(r => r).ToArray()
            };

            return View(model);
        }

        // Zeigt Formular zur Erstellung eines neuen Benutzers an. Hier können auch die erweiterten Stammdaten und die primäre Rolle ausgewählt werden.
        public IActionResult Create()
        {
            SetRoleSelection();
            return View(new BenutzerCreateViewModel());
        }

        // Erstellt neuen Benutzer und weist Rollen gemäß Hierarchie zu.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BenutzerCreateViewModel model)
        {
            model.Vorname = (model.Vorname ?? string.Empty).Trim();
            model.Nachname = (model.Nachname ?? string.Empty).Trim();
            model.Email = (model.Email ?? string.Empty).Trim();

            if (!ModelState.IsValid)
            {
                SetRoleSelection(model.Rolle);
                return View(model);
            }

            if (string.Equals(model.Rolle, RoleNames.Admin, StringComparison.OrdinalIgnoreCase) && !model.Aktiv)
            {
                ModelState.AddModelError(nameof(model.Aktiv), "Admin-Benutzer dürfen nicht auf inaktiv gesetzt werden.");
                SetRoleSelection(model.Rolle);
                return View(model);
            }

            // Identity-Benutzer aus Formularwerten erstellen.
            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                Vorname = model.Vorname,
                Nachname = model.Nachname,
                Aktiv = model.Aktiv,
                EmailConfirmed = true
            };

            // Benutzer mit Passwort erstellen. Rollen werden erst nach erfolgreicher Benutzeranlage zugewiesen, um Inkonsistenzen zu vermeiden.
            var createResult = await _userManager.CreateAsync(user, model.Passwort);
            if (!createResult.Succeeded)
            {
                AddIdentityErrors(createResult);
                SetRoleSelection(model.Rolle);
                return View(model);
            }

            // Rollen erst nach erfolgreicher Benutzeranlage zuweisen.
            var assignResult = await AssignHierarchicalRolesAsync(user, model.Rolle);
            if (!assignResult.Succeeded)
            {
                // Rollenzuweisung fehlgeschlagen -> Benutzer wieder entfernen, um Inkonsistenz zu vermeiden.
                await _userManager.DeleteAsync(user);
                AddIdentityErrors(assignResult);
                SetRoleSelection(model.Rolle);
                return View(model);
            }

            return RedirectToAction(nameof(Index));
        }

        // Zeigt Formular zur Bearbeitung eines bestehenden Benutzers an. Hier können Stammdaten, primäre Rolle und optional das Passwort geändert werden.
        public async Task<IActionResult> Edit(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new BenutzerEditViewModel
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                Vorname = user.Vorname,
                Nachname = user.Nachname,
                Aktiv = user.Aktiv,
                Rolle = RoleNames.GetPrimaryRole(roles)
            };

            SetRoleSelection(model.Rolle);
            return View(model);
        }

        // Aktualisiert Stammdaten, Rollen und optional das Passwort.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(BenutzerEditViewModel model, bool passwortAendern = false)
        {
            model.Vorname = (model.Vorname ?? string.Empty).Trim();
            model.Nachname = (model.Nachname ?? string.Empty).Trim();
            model.Email = (model.Email ?? string.Empty).Trim();

            // Passwortänderung nur dann prüfen, wenn sie explizit aktiviert wurde.
            var wantsPasswordChange = passwortAendern;

            if (!wantsPasswordChange)
            {
                model.NeuesPasswort = null;
                model.NeuesPasswortBestaetigung = null;
                ModelState.Remove(nameof(model.NeuesPasswort));
                ModelState.Remove(nameof(model.NeuesPasswortBestaetigung));
            }
            else if (string.IsNullOrWhiteSpace(model.NeuesPasswort))
            {
                ModelState.AddModelError(nameof(model.NeuesPasswort), "Bitte geben Sie ein neues Passwort ein.");
            }
            else if (!string.Equals(model.NeuesPasswort, model.NeuesPasswortBestaetigung, StringComparison.Ordinal))
            {
                ModelState.AddModelError(nameof(model.NeuesPasswortBestaetigung), "Neues Passwort und Bestätigung stimmen nicht überein.");
            }

            if (!ModelState.IsValid)
            {
                SetRoleSelection(model.Rolle);
                return View(model);
            }

            var user = await _userManager.FindByIdAsync(model.Id);
            if (user == null)
            {
                return NotFound();
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            var isCurrentlyAdmin = currentRoles.Contains(RoleNames.Admin, StringComparer.OrdinalIgnoreCase);
            var willBeAdmin = string.Equals(model.Rolle, RoleNames.Admin, StringComparison.OrdinalIgnoreCase);
            var isOrWillBeAdmin = isCurrentlyAdmin || willBeAdmin;

            if (isOrWillBeAdmin && !model.Aktiv)
            {
                ModelState.AddModelError(nameof(model.Aktiv), "Admin-Benutzer dürfen nicht auf inaktiv gesetzt werden.");
                SetRoleSelection(model.Rolle);
                return View(model);
            }

            // Letzter verbleibender Admin darf nicht auf eine niedrigere Rolle herabgestuft werden.
            // Da die Benutzerverwaltung ausschließlich Admins offensteht, entspricht diese Prüfung auch der Regel
            // "ein einzelner Admin darf sich nicht selbst herabstufen", weil nur ein Admin diesen Aufruf auslösen kann.
            if (isCurrentlyAdmin && !willBeAdmin)
            {
                var verbleibendeAdmins = await _userManager.GetUsersInRoleAsync(RoleNames.Admin);
                if (verbleibendeAdmins.Count <= 1)
                {
                    ModelState.AddModelError(nameof(model.Rolle), "Der letzte verbleibende Admin kann nicht auf eine niedrigere Rolle herabgestuft werden. Bitte zunächst einen weiteren Admin anlegen.");
                    SetRoleSelection(model.Rolle);
                    return View(model);
                }
            }

            // Stammdaten aktualisieren.
            user.Vorname = model.Vorname;
            user.Nachname = model.Nachname;
            user.Email = model.Email;
            user.UserName = model.Email;
            user.Aktiv = model.Aktiv;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                AddIdentityErrors(updateResult);
                SetRoleSelection(model.Rolle);
                return View(model);
            }

            // Rollen hierarchisch konsistent aktualisieren. Alle alten Rollen werden entfernt und die neuen Rollen gemäß der Hierarchie zugewiesen, um Inkonsistenzen zu vermeiden.
            var rolesResult = await AssignHierarchicalRolesAsync(user, model.Rolle);
            if (!rolesResult.Succeeded)
            {
                AddIdentityErrors(rolesResult);
                SetRoleSelection(model.Rolle);
                return View(model);
            }

            // Passwort nur aktualisieren, wenn ein neues Passwort eingegeben wurde. Dadurch wird vermieden, dass das Passwort unabsichtlich zurückgesetzt wird, wenn das Passwortfeld leer gelassen wird.
            if (wantsPasswordChange)
            {
                var neuesPasswort = model.NeuesPasswort;
                if (string.IsNullOrWhiteSpace(neuesPasswort))
                {
                    ModelState.AddModelError(nameof(model.NeuesPasswort), "Bitte geben Sie ein neues Passwort ein.");
                    SetRoleSelection(model.Rolle);
                    return View(model);
                }

                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var passwordResult = await _userManager.ResetPasswordAsync(user, token, neuesPasswort);
                if (!passwordResult.Succeeded)
                {
                    AddIdentityErrors(passwordResult);
                    SetRoleSelection(model.Rolle);
                    return View(model);
                }
            }

            return RedirectToAction(nameof(Index));
        }

        // Weist Rollen gemäß Hierarchie zu. Alle alten Rollen werden entfernt und die neuen Rollen gemäß der Hierarchie zugewiesen, um Inkonsistenzen zu vermeiden. Beispiel: Wenn "Admin" ausgewählt wird, werden automatisch auch "Manager" und "Employee" zugewiesen.
        private async Task<IdentityResult> AssignHierarchicalRolesAsync(ApplicationUser user, string selectedRole)
        {
            // Zielrollen aus Hierarchie bestimmen (z. B. Admin enthält auch Manager/Employee).
            var rolesToAssign = RoleNames.ExpandHierarchy(selectedRole).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var currentRoles = await _userManager.GetRolesAsync(user);

            // Vor dem Neuaufbau alle alten Rollen entfernen.
            var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!removeResult.Succeeded)
            {
                return removeResult;
            }

            return await _userManager.AddToRolesAsync(user, rolesToAssign);
        }

        // Bereitet die Rollenauswahl für die Views vor. Alle verfügbaren Rollen werden bereitgestellt, und die aktuell ausgewählte Rolle wird markiert, damit sie im Dropdown korrekt angezeigt wird.
        private void SetRoleSelection(string? selectedRole = null)
        {
            // Value = technischer Rollenname (Identity), Text = deutscher Anzeigename.
            var options = RoleNames.All
                .Select(r => new SelectListItem(RoleNames.DisplayName(r), r))
                .ToList();
            ViewBag.RoleOptions = new SelectList(options, "Value", "Text", selectedRole ?? RoleNames.Employee);
        }

        // Fügt Fehler aus IdentityResult zum ModelState hinzu, damit sie in der View angezeigt werden können. Dies ermöglicht eine konsistente Fehlerbehandlung und -anzeige in den Views, z.B. bei ungültigen Passwörtern oder fehlgeschlagenen Rollenzuweisungen.
        private void AddIdentityErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }
    }
}
