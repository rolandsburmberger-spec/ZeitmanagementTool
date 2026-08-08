using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.ViewModels;

namespace ZeitmanagementTool.ViewComponents
{
    public class AktiveZeiterfassungViewComponent : ViewComponent
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AktiveZeiterfassungViewComponent(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var userId = _userManager.GetUserId(HttpContext.User);
            if (string.IsNullOrWhiteSpace(userId) || !(HttpContext.User.Identity?.IsAuthenticated ?? false))
            {
                return Content(string.Empty);
            }

            var aktive = await _context.Zeiterfassungen
                .Include(z => z.Aufgabe)
                .Where(z => z.BenutzerId == userId && (z.IstAktiv || z.IstUnterbrochen) && !z.Endzeit.HasValue)
                .OrderByDescending(z => z.Startzeit)
                .FirstOrDefaultAsync();

            if (aktive == null)
            {
                return Content(string.Empty);
            }

            // NettoMinuten verwendet intern DateTime.UtcNow, aber Startzeit ist lokale Zeit.
            // Deshalb berechnen wir die Nettosekunden selbst mit lokaler Zeit, um Zeitzonenversatz zu vermeiden.
            var now = DateTime.Now;
            int nettoSekunden;
            if (aktive.IstUnterbrochen && aktive.UnterbrochenAm.HasValue)
            {
                // Bei Unterbrechung: ab UnterbrochenAm eingefroren – die Unterbrechungszeit
                // zählt nicht als Arbeitszeit (gleiche Semantik wie bei der manuellen Pause).
                var brutto = (int)(aktive.UnterbrochenAm.Value - aktive.Startzeit).TotalSeconds;
                nettoSekunden = Math.Max(0, brutto - aktive.PauseGesamtSekunden);
            }
            else if (aktive.IstPausiert)
            {
                // Bei Pause: ab PauseStartzeit eingefroren – nur bereits gelaufene Zeit zählt.
                var brutto = (int)(now - aktive.Startzeit).TotalSeconds;
                var pauseAktuellSek = aktive.PauseStartzeit.HasValue
                    ? (int)(now - aktive.PauseStartzeit.Value).TotalSeconds
                    : 0;
                var pauseGesamtSek = aktive.PauseGesamtSekunden + pauseAktuellSek;
                nettoSekunden = Math.Max(0, brutto - pauseGesamtSek);
            }
            else
            {
                var brutto = (int)(now - aktive.Startzeit).TotalSeconds;
                nettoSekunden = Math.Max(0, brutto - aktive.PauseGesamtSekunden);
            }

            var unterbrechungSekunden = (aktive.IstUnterbrochen && aktive.UnterbrochenAm.HasValue)
                ? Math.Max(0, (int)(now - aktive.UnterbrochenAm.Value).TotalSeconds)
                : 0;

            var pauseSekunden = (aktive.IstPausiert && aktive.PauseStartzeit.HasValue)
                ? Math.Max(0, (int)(now - aktive.PauseStartzeit.Value).TotalSeconds)
                : 0;

            var model = new AktiveZeiterfassungViewModel
            {
                ZeiterfassungId = aktive.ZeiterfassungId,
                AufgabeId = aktive.AufgabeId,
                AufgabeTitel = aktive.Aufgabe?.Titel ?? "Aufgabe",
                IstPausiert = aktive.IstPausiert,
                IstUnterbrochen = aktive.IstUnterbrochen,
                NettoSekunden = nettoSekunden,
                RenderZeitUtc = DateTime.UtcNow,
                PauseGestartetAm = aktive.PauseStartzeit,
                UnterbrechungSekunden = unterbrechungSekunden,
                PauseSekunden = pauseSekunden
            };

            return View(model);
        }
    }
}
