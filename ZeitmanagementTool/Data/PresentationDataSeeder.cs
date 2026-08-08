using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Constants;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.Services;

namespace ZeitmanagementTool.Data
{
    public static class PresentationDataSeeder
    {
        private const string ArchivedFinalStatus = Aufgabe.StatusErledigt;
        private const string SavedEntryMarkerTitle = "[SYSTEM-SAVED]";
        private const string AutoStatusEntryPrefix = "[AUTO-STATUS]";
        private const string AutoBookingEntryPrefix = "[AUTO-BOOKING]";
        private const string AutoTimeEntryPrefix = "[AUTO-TIME]";
        private const string InternalTaskTitle = "Intern";
        private static readonly DateTime ReportingStartDate = new(2026, 3, 1);

        private sealed record UserSeed(string Email, string Password, string Vorname, string Nachname, string Rolle, bool IsProtectedAccount = false);
        private sealed record TaskSeed(
            string Titel,
            string Beschreibung,
            string Status,
            string Prioritaet,
            string KundeName,
            int? DueInDays,
            bool IsArchived,
            string[] ZugewiesenAn);

        public static async Task SeedAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
            var logger = loggerFactory.CreateLogger("PresentationDataSeeder");
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();

            var correctedArchivedTasks = await NormalizeArchivedTaskStatusesAsync(context);

            var usersByEmail = await EnsureUsersAsync(userManager);
            var customersByName = await EnsureCustomersAsync(context);
            await EnsureTasksAsync(context, usersByEmail, customersByName);
            await EnsureCommentsAsync(context, usersByEmail);

            await context.SaveChangesAsync();

            // Gefüllte Tagesberichte und Beispiel-Zeiterfassungen, damit die Demo
            // nicht mit leerer Berichtsliste und 90 offenen Berichtstagen startet.
            await EnsureReportsAndEntriesAsync(context, usersByEmail, customersByName);
            await EnsureTimeTrackingAsync(context, usersByEmail);

            await EnsureNotificationsAsync(context, notificationService, usersByEmail);

            logger.LogInformation("Vorführdaten vorbereitet. Bereinigte archivierte Aufgaben mit unzulässigem Status: {Count}", correctedArchivedTasks);
        }

        private static async Task<int> NormalizeArchivedTaskStatusesAsync(ApplicationDbContext context)
        {
            var invalidArchivedTasks = await context.Aufgaben
                .Where(a => a.IsArchived && (a.Status == null || (a.Status != Aufgabe.StatusFertig && a.Status != Aufgabe.StatusErledigt)))
                .ToListAsync();

            if (invalidArchivedTasks.Count == 0)
            {
                return 0;
            }

            foreach (var task in invalidArchivedTasks)
            {
                task.Status = ArchivedFinalStatus;
                task.ErledigtAm ??= DateTime.UtcNow;
                task.ArchivedAt ??= DateTime.UtcNow;
            }

            await context.SaveChangesAsync();
            return invalidArchivedTasks.Count;
        }

        private static async Task<Dictionary<string, ApplicationUser>> EnsureUsersAsync(UserManager<ApplicationUser> userManager)
        {
            var seeds = new[]
            {
                new UserSeed("admin@zeitmanagement.local", "Admin123!", "System", "Admin", RoleNames.Admin, true),
                new UserSeed("man1@zeitmanagement.local", "Manager123!", "Michael", "Meyer", RoleNames.Manager, true),
                new UserSeed("emp1@zeitmanagement.local", "Employe123!", "Max", "Mustermann", RoleNames.Employee, true),
                new UserSeed("man2@zeitmanagement.local", "Manager123!", "Julia", "Becker", RoleNames.Manager),
                new UserSeed("emp2@zeitmanagement.local", "Employe123!", "Anna", "Keller", RoleNames.Employee),
                new UserSeed("emp3@zeitmanagement.local", "Employe123!", "Lukas", "Hoffmann", RoleNames.Employee),
                new UserSeed("emp4@zeitmanagement.local", "Employe123!", "Sofia", "Wagner", RoleNames.Employee),
                new UserSeed("emp5@zeitmanagement.local", "Employe123!", "Jonas", "Schröder", RoleNames.Employee)
            };

            var result = new Dictionary<string, ApplicationUser>(StringComparer.OrdinalIgnoreCase);

            foreach (var seed in seeds)
            {
                var user = await userManager.FindByEmailAsync(seed.Email);
                if (user == null)
                {
                    user = new ApplicationUser
                    {
                        UserName = seed.Email,
                        Email = seed.Email,
                        Vorname = seed.Vorname,
                        Nachname = seed.Nachname,
                        Aktiv = true,
                        EmailConfirmed = true
                    };

                    var createResult = await userManager.CreateAsync(user, seed.Password);
                    if (!createResult.Succeeded)
                    {
                        throw new InvalidOperationException($"Benutzer '{seed.Email}' konnte nicht angelegt werden: {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
                    }
                }

                if (!seed.IsProtectedAccount)
                {
                    user.Aktiv = true;
                    if (string.IsNullOrWhiteSpace(user.Vorname)) user.Vorname = seed.Vorname;
                    if (string.IsNullOrWhiteSpace(user.Nachname)) user.Nachname = seed.Nachname;
                    await userManager.UpdateAsync(user);
                }

                // Bestehenden Admin nicht in Rolle/Passwort anfassen.
                if (!string.Equals(seed.Email, "admin@zeitmanagement.local", StringComparison.OrdinalIgnoreCase))
                {
                    var targetRoles = RoleNames.ExpandHierarchy(seed.Rolle).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    var currentRoles = await userManager.GetRolesAsync(user);

                    var rolesToRemove = currentRoles
                        .Except(targetRoles, StringComparer.OrdinalIgnoreCase)
                        .ToArray();
                    if (rolesToRemove.Length > 0)
                    {
                        await userManager.RemoveFromRolesAsync(user, rolesToRemove);
                        currentRoles = await userManager.GetRolesAsync(user);
                    }

                    var missingRoles = targetRoles
                        .Except(currentRoles, StringComparer.OrdinalIgnoreCase)
                        .ToArray();
                    if (missingRoles.Length > 0)
                    {
                        await userManager.AddToRolesAsync(user, missingRoles);
                    }
                }

                result[seed.Email] = user;
            }

            return result;
        }

        private static async Task<Dictionary<string, Kunde>> EnsureCustomersAsync(ApplicationDbContext context)
        {
            var activeNames = new[]
            {
                "Interne Leistungen",
                "Nordstern Maschinenbau GmbH",
                "Rheinland Logistik AG",
                "Bergblick Hotelbetriebe",
                "Hanseatische IT-Systeme GmbH",
                "Kronen Apotheke Verbund",
                "Mittelstadt Energieversorgung",
                "Weber Immobilienverwaltung",
                "Lindenhof Pflegezentrum",
                "Fischer Werkzeughandel"
            };

            var archivedNames = new[]
            {
                "Atlas Druckservice",
                "Seeblick Eventtechnik",
                "Müller Bürobedarf"
            };

            var internalCustomer = await context.Kunden.FirstOrDefaultAsync(k => k.Id == 1);
            if (internalCustomer == null)
            {
                context.Kunden.Add(new Kunde
                {
                    Id = 1,
                    Name = "Interne Leistungen",
                    IsArchived = false,
                    ArchivedAt = null
                });
                await context.SaveChangesAsync();
            }
            else if (internalCustomer.IsArchived)
            {
                internalCustomer.IsArchived = false;
                internalCustomer.ArchivedAt = null;
                await context.SaveChangesAsync();
            }

            foreach (var name in activeNames)
            {
                var customer = await context.Kunden.FirstOrDefaultAsync(k => k.Name == name);
                if (customer == null)
                {
                    context.Kunden.Add(new Kunde
                    {
                        Name = name,
                        IsArchived = false,
                        ArchivedAt = null
                    });
                }
                else if (customer.IsArchived)
                {
                    customer.IsArchived = false;
                    customer.ArchivedAt = null;
                }
            }

            foreach (var name in archivedNames)
            {
                var customer = await context.Kunden.FirstOrDefaultAsync(k => k.Name == name);
                if (customer == null)
                {
                    context.Kunden.Add(new Kunde
                    {
                        Name = name,
                        IsArchived = true,
                        ArchivedAt = DateTime.UtcNow.AddDays(-45)
                    });
                }
                else if (!customer.IsArchived)
                {
                    customer.IsArchived = true;
                    customer.ArchivedAt = customer.ArchivedAt ?? DateTime.UtcNow.AddDays(-45);
                }
            }

            await context.SaveChangesAsync();

            var allCustomers = await context.Kunden.ToListAsync();
            return allCustomers.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        }

        private static async Task EnsureTasksAsync(
            ApplicationDbContext context,
            IReadOnlyDictionary<string, ApplicationUser> usersByEmail,
            IReadOnlyDictionary<string, Kunde> customersByName)
        {
            var managerId = usersByEmail["man1@zeitmanagement.local"].Id;

            var seeds = new List<TaskSeed>
            {
                new("Serverwartung Produktionsumgebung", "Regelmäßige Wartung der produktiven Server inklusive Sicherheitsupdates.", Aufgabe.StatusOffen, "Hoch", "Nordstern Maschinenbau GmbH", -3, false, ["emp1@zeitmanagement.local", "emp2@zeitmanagement.local"]),
                new("Datenschnittstelle ERP prüfen", "Fehlermeldungen der nächtlichen Datenübertragung auswerten und beheben.", Aufgabe.StatusInBearbeitung, "Hoch", "Rheinland Logistik AG", 2, false, ["emp3@zeitmanagement.local"]),
                new("WLAN-Ausleuchtung dokumentieren", "Messprotokoll für alle Etagen vervollständigen.", Aufgabe.StatusOffen, "Mittel", "Bergblick Hotelbetriebe", 10, false, ["emp4@zeitmanagement.local"]),
                new("Backup-Richtlinie aktualisieren", "Aufbewahrungsfristen mit Fachabteilung abstimmen.", Aufgabe.StatusFertig, "Mittel", "Hanseatische IT-Systeme GmbH", 18, false, ["emp1@zeitmanagement.local"]),
                new("Telefonanlage Standorte Nord", "Mehrere Rufgruppen für den Standort Nord konfigurieren.", Aufgabe.StatusErledigt, "Niedrig", "Kronen Apotheke Verbund", 25, false, ["emp5@zeitmanagement.local"]),
                new("Quartalsreport Energiedaten", "Verbrauchsdaten plausibilisieren und Report exportieren.", Aufgabe.StatusOffen, "Hoch", "Mittelstadt Energieversorgung", 35, false, ["emp2@zeitmanagement.local"]),
                new("Mietvertrag-Archiv digitalisieren", "Papierakten scannen und strukturieren.", Aufgabe.StatusInBearbeitung, "Mittel", "Weber Immobilienverwaltung", -6, false, ["emp3@zeitmanagement.local", "emp4@zeitmanagement.local"]),
                new("Dienstplanmodul testen", "Regeltests für Wochenwechsel durchführen.", Aufgabe.StatusInBearbeitung, "Niedrig", "Lindenhof Pflegezentrum", -2, false, ["emp5@zeitmanagement.local"]),
                new("Etikettendruck Kalibrierung", "Druckerprofile an neue Etikettenrollen anpassen.", Aufgabe.StatusOffen, "Mittel", "Fischer Werkzeughandel", -1, false, ["emp2@zeitmanagement.local"]),
                new("Benutzerrechte Prüfung Einkauf", "Rollenkonzept im Einkaufsbereich prüfen und dokumentieren.", Aufgabe.StatusOffen, "Hoch", "Nordstern Maschinenbau GmbH", 1, false, ["emp1@zeitmanagement.local"]),
                new("Monitoring Alarmstufen feintunen", "Schwellwerte für Auslastung und Datenbanklatenz überarbeiten.", Aufgabe.StatusInBearbeitung, "Hoch", "Hanseatische IT-Systeme GmbH", 16, false, ["emp3@zeitmanagement.local"]),
                new("Inventur mobile Geräte", "Aktuellen Bestand aufnehmen und Seriennummern abgleichen.", Aufgabe.StatusOffen, "Niedrig", "Rheinland Logistik AG", 22, false, ["emp4@zeitmanagement.local"]),
                new("Schulungsunterlagen Teams aktualisieren", "Anleitung für neue Teams-Funktionen ergänzen.", Aufgabe.StatusFertig, "Mittel", "Bergblick Hotelbetriebe", 28, false, ["emp5@zeitmanagement.local"]),
                new("Digitale Signaturen einführen", "Pilotgruppe vorbereiten und Zertifikate ausrollen.", Aufgabe.StatusOffen, "Hoch", "Mittelstadt Energieversorgung", 6, false, ["emp2@zeitmanagement.local", "emp3@zeitmanagement.local"]),
                new("Patchfenster Q2 planen", "Abstimmung mit Fachabteilungen und Betriebsrat.", Aufgabe.StatusErledigt, "Mittel", "Kronen Apotheke Verbund", null, false, ["emp1@zeitmanagement.local"]),
                new("Archivscanner Austausch", "Defektes Gerät ersetzen und Treiber aktualisieren.", Aufgabe.StatusErledigt, "Niedrig", "Weber Immobilienverwaltung", -15, true, ["emp4@zeitmanagement.local"]),
                new("Nutzerkonten Altstand bereinigen", "Inaktive Konten prüfen und dokumentieren.", Aufgabe.StatusFertig, "Mittel", "Lindenhof Pflegezentrum", -20, true, ["emp5@zeitmanagement.local"]),
                new("VPN-Profil Außendienst", "Neues Profil testen und Rollout vorbereiten.", Aufgabe.StatusErledigt, "Hoch", "Fischer Werkzeughandel", -8, true, ["emp2@zeitmanagement.local"]),
                new("Dateiablage Konsolidierung", "Veraltete Projektordner zusammenführen.", Aufgabe.StatusFertig, "Niedrig", "Hanseatische IT-Systeme GmbH", -4, true, ["emp3@zeitmanagement.local"]),
                new("Druckserver Migration", "Alten Druckserver ablösen und Freigaben prüfen.", Aufgabe.StatusErledigt, "Hoch", "Nordstern Maschinenbau GmbH", -30, true, ["emp1@zeitmanagement.local"]),
                new("Wartungsvertrag prüfen", "Leistungsumfang mit Dienstleister abstimmen.", Aufgabe.StatusFertig, "Mittel", "Rheinland Logistik AG", -12, true, ["emp4@zeitmanagement.local"])
            };

            var seedTitles = seeds.Select(s => s.Titel).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var existingTasks = await context.Aufgaben
                .Include(a => a.ZugewieseneBenutzer)
                .Where(a => seedTitles.Contains(a.Titel))
                .ToListAsync();

            var existingByTitle = existingTasks.ToDictionary(a => a.Titel, StringComparer.OrdinalIgnoreCase);

            foreach (var seed in seeds)
            {
                if (!customersByName.TryGetValue(seed.KundeName, out var customer))
                {
                    continue;
                }

                if (!existingByTitle.TryGetValue(seed.Titel, out var task))
                {
                    task = new Aufgabe
                    {
                        Titel = seed.Titel,
                        Erstellungsdatum = DateTime.Now.AddDays(-30),
                        ErstelltVonBenutzerId = managerId
                    };

                    context.Aufgaben.Add(task);
                    existingByTitle[seed.Titel] = task;
                }

                task.Beschreibung = seed.Beschreibung;
                task.Status = seed.Status;
                task.Prioritaet = seed.Prioritaet;
                task.KundeId = customer.Id;
                task.Faelligkeitsdatum = seed.DueInDays.HasValue ? DateTime.Today.AddDays(seed.DueInDays.Value) : null;
                task.IsArchived = seed.IsArchived;
                task.ArchivedAt = seed.IsArchived ? (task.ArchivedAt ?? DateTime.UtcNow.AddDays(-10)) : null;

                if (task.IsArchived && !task.IstErledigtStatus())
                {
                    task.Status = ArchivedFinalStatus;
                }

                task.ErledigtAm = task.IstErledigtStatus() ? (task.ErledigtAm ?? DateTime.UtcNow.AddDays(-5)) : null;

                var assignedUsers = seed.ZugewiesenAn
                    .Where(usersByEmail.ContainsKey)
                    .Select(email => usersByEmail[email])
                    .ToList();

                task.ZugewiesenerBenutzerId = assignedUsers.FirstOrDefault()?.Id;
                task.ZugewieseneBenutzer.Clear();
                foreach (var assigned in assignedUsers)
                {
                    task.ZugewieseneBenutzer.Add(assigned);
                }
            }

            await context.SaveChangesAsync();
        }

        private static async Task EnsureReportsAndEntriesAsync(
            ApplicationDbContext context,
            IReadOnlyDictionary<string, ApplicationUser> usersByEmail,
            IReadOnlyDictionary<string, Kunde> customersByName)
        {
            var today = DateTime.Today;
            var periodStart = new DateTime(today.Year, today.Month, 1).AddMonths(-1);
            if (periodStart < ReportingStartDate)
            {
                periodStart = ReportingStartDate;
            }

            var periodEnd = today.AddDays(-1).Date;
            if (periodEnd < periodStart)
            {
                return;
            }

            var targetUsers = new[]
            {
                usersByEmail["emp1@zeitmanagement.local"],
                usersByEmail["emp2@zeitmanagement.local"],
                usersByEmail["emp3@zeitmanagement.local"],
                usersByEmail["emp4@zeitmanagement.local"],
                usersByEmail["man1@zeitmanagement.local"]
            };

            foreach (var user in targetUsers)
            {
                user.Aktiv = true;
                user.KernzeitStart = new TimeSpan(8, 0, 0);
                user.KernzeitEnde = new TimeSpan(16, 30, 0);
                user.StandardPauseMinuten = 30;
                user.ArbeitetMontag = true;
                user.ArbeitetDienstag = true;
                user.ArbeitetMittwoch = true;
                user.ArbeitetDonnerstag = true;
                user.ArbeitetFreitag = true;
                user.ArbeitetSamstag = false;
                user.ArbeitetSonntag = false;
            }

            await context.SaveChangesAsync();

            var targetUserIds = targetUsers.Select(u => u.Id).ToList();
            var reportsToReplace = await context.Tagesberichte
                .Where(r => targetUserIds.Contains(r.UserId) && r.Datum >= periodStart && r.Datum <= periodEnd)
                .ToListAsync();

            if (reportsToReplace.Count > 0)
            {
                context.Tagesberichte.RemoveRange(reportsToReplace);
                await context.SaveChangesAsync();
            }

            var internCustomer = customersByName["Interne Leistungen"];
            var internTask = await EnsureInternalTaskAsync(context, internCustomer.Id);

            var activeTasks = await context.Aufgaben
                .Include(a => a.Kunde)
                .Include(a => a.ZugewieseneBenutzer)
                .Where(a => !a.IsArchived && a.KundeId.HasValue)
                .OrderBy(a => a.AufgabeId)
                .ToListAsync();

            if (activeTasks.Count == 0)
            {
                return;
            }

            var emp1 = usersByEmail["emp1@zeitmanagement.local"];
            var emp1Days = BuildWorkingDays(periodStart, periodEnd, emp1).ToList();
            if (emp1Days.Count < 16)
            {
                return;
            }

            var emp1NoReportDay = emp1Days[2];
            var emp1DraftDay = emp1Days[8];
            var emp1YellowDays = new HashSet<DateTime> { emp1Days[5], emp1Days[14] };
            var emp1AutoTimeDays = new HashSet<DateTime> { emp1Days[1], emp1Days[11] };
            var emp1SpecialDays = new Dictionary<DateTime, string>
            {
                [emp1Days[6]] = Tagesbericht.StatusUrlaub,
                [emp1Days[12]] = Tagesbericht.StatusKrank,
                [emp1Days[18]] = Tagesbericht.StatusFeiertag,
                [emp1Days[22]] = Tagesbericht.StatusBerufsschule
            };

            foreach (var day in emp1Days)
            {
                if (day == emp1NoReportDay)
                {
                    continue;
                }

                if (emp1SpecialDays.TryGetValue(day, out var specialStatus))
                {
                    var report = CreateReport(emp1, day, specialStatus);
                    context.Tagesberichte.Add(report);
                    AddAutoStatusEntry(context, report, internCustomer.Id, internTask?.AufgabeId, specialStatus);
                    AddSavedMarkerEntry(context, report, internCustomer.Id);
                    continue;
                }

                var workReport = CreateReport(emp1, day, Tagesbericht.StatusArbeitstag);
                context.Tagesberichte.Add(workReport);

                if (day == emp1DraftDay)
                {
                    var task = PickTaskForUser(activeTasks, emp1.Id, 0);
                    AddManualEntry(context, workReport, task, day.AddHours(8), day.AddHours(12),
                        "Abstimmung Infrastruktur", "Technische Abstimmung mit dem Kunden zur Standortvernetzung.");
                    continue;
                }

                if (emp1YellowDays.Contains(day))
                {
                    var task = PickTaskForUser(activeTasks, emp1.Id, 1);
                    AddManualEntry(context, workReport, task, day.AddHours(8), day.AddHours(12),
                        "Systemanalyse", "Protokolle analysiert und Maßnahmenkatalog vorbereitet.");
                    AddManualEntry(context, workReport, task, day.AddHours(12).AddMinutes(30), day.AddHours(15).AddMinutes(30),
                        "Umsetzung", "Konfigurationsanpassungen umgesetzt und dokumentiert.");
                    AddAutoBookingEntry(context, workReport, internCustomer.Id, internTask?.AufgabeId, 60);
                    AddSavedMarkerEntry(context, workReport, internCustomer.Id);
                    continue;
                }

                if (emp1AutoTimeDays.Contains(day))
                {
                    AddSavedMarkerEntry(context, workReport, internCustomer.Id);
                    continue;
                }

                var greenTask = PickTaskForUser(activeTasks, emp1.Id, day.Day % 4);
                AddManualEntry(context, workReport, greenTask, day.AddHours(8), day.AddHours(12),
                    "Kundenanforderung umsetzen", "Arbeitspaket strukturiert umgesetzt und intern abgestimmt.");
                AddManualEntry(context, workReport, greenTask, day.AddHours(12).AddMinutes(30), day.AddHours(16).AddMinutes(30),
                    "Qualitätssicherung", "Ergebnisse geprüft und Übergabe vorbereitet.");
                AddSavedMarkerEntry(context, workReport, internCustomer.Id);
            }

            SeedSecondaryUserReports(context, usersByEmail["emp2@zeitmanagement.local"], activeTasks, internCustomer.Id, internTask?.AufgabeId, periodEnd, 6, Tagesbericht.StatusUrlaub);
            SeedSecondaryUserReports(context, usersByEmail["emp3@zeitmanagement.local"], activeTasks, internCustomer.Id, internTask?.AufgabeId, periodEnd, 5, Tagesbericht.StatusKrank);
            SeedSecondaryUserReports(context, usersByEmail["emp4@zeitmanagement.local"], activeTasks, internCustomer.Id, internTask?.AufgabeId, periodEnd, 4, Tagesbericht.StatusBerufsschule);

            // Der Demo-Zugang ist der Admin: Ohne eigene Berichte wirkt der Tagesberichte-Bereich
            // beim ersten Öffnen leer ("90 offene Berichtstage"). Deshalb bekommt der Admin
            // gespeicherte Tagesberichte für alle Arbeitstage seit Beginn des Berichtszeitraums.
            await SeedAdminReportsAsync(context, activeTasks, internCustomer.Id, periodEnd);

            await context.SaveChangesAsync();
        }

        private static async Task SeedAdminReportsAsync(
            ApplicationDbContext context,
            IReadOnlyList<Aufgabe> activeTasks,
            int internCustomerId,
            DateTime periodEnd)
        {
            var admin = await context.Users.FirstOrDefaultAsync(u => u.Email == "admin@zeitmanagement.local");
            if (admin == null || activeTasks.Count == 0)
            {
                return;
            }

            admin.KernzeitStart = new TimeSpan(8, 0, 0);
            admin.KernzeitEnde = new TimeSpan(16, 30, 0);
            admin.StandardPauseMinuten = 30;
            admin.ArbeitetMontag = true;
            admin.ArbeitetDienstag = true;
            admin.ArbeitetMittwoch = true;
            admin.ArbeitetDonnerstag = true;
            admin.ArbeitetFreitag = true;
            admin.ArbeitetSamstag = false;
            admin.ArbeitetSonntag = false;

            var vorhandeneBerichte = await context.Tagesberichte
                .Where(r => r.UserId == admin.Id && r.Datum >= ReportingStartDate && r.Datum <= periodEnd)
                .ToListAsync();
            if (vorhandeneBerichte.Count > 0)
            {
                context.Tagesberichte.RemoveRange(vorhandeneBerichte);
                await context.SaveChangesAsync();
            }

            foreach (var day in BuildWorkingDays(ReportingStartDate, periodEnd, admin))
            {
                var report = CreateReport(admin, day, Tagesbericht.StatusArbeitstag);
                context.Tagesberichte.Add(report);

                var vormittagsTask = PickTaskForUser(activeTasks, admin.Id, day.Day % activeTasks.Count);
                var nachmittagsTask = PickTaskForUser(activeTasks, admin.Id, (day.Day + 1) % activeTasks.Count);
                AddManualEntry(context, report, vormittagsTask, day.AddHours(8), day.AddHours(12),
                    "Projektkoordination", "Abstimmung mit Team und Kunden, Aufgabenplanung aktualisiert.");
                AddManualEntry(context, report, nachmittagsTask, day.AddHours(12).AddMinutes(30), day.AddHours(16).AddMinutes(30),
                    "Umsetzung und Review", "Arbeitspakete umgesetzt, Ergebnisse geprüft und dokumentiert.");
                AddSavedMarkerEntry(context, report, internCustomerId);
            }
        }

        private static async Task<Tagesbericht> GetOrCreateReportAsync(ApplicationDbContext context, ApplicationUser user, DateTime date, string status)
        {
            var report = await context.Tagesberichte
                .Include(t => t.Eintraege)
                .FirstOrDefaultAsync(t => t.UserId == user.Id && t.Datum.Date == date.Date);

            if (report != null)
            {
                if (string.IsNullOrWhiteSpace(report.Tagesstatus))
                {
                    report.Tagesstatus = status;
                }

                return report;
            }

            report = new Tagesbericht
            {
                Datum = date.Date,
                Titel = date.Date.ToString("dd.MM.yyyy"),
                Inhalt = string.Empty,
                Startzeit = user.KernzeitStart,
                Endzeit = user.KernzeitEnde,
                PauseMinuten = Math.Max(30, user.StandardPauseMinuten),
                SollArbeitszeitMinuten = 480,
                Tagesstatus = status,
                UserId = user.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            context.Tagesberichte.Add(report);
            await context.SaveChangesAsync();
            return report;
        }

        private static async Task EnsureTimeTrackingAsync(ApplicationDbContext context, IReadOnlyDictionary<string, ApplicationUser> usersByEmail)
        {
            var today = DateTime.Today;
            var periodStart = new DateTime(today.Year, today.Month, 1).AddMonths(-1);
            if (periodStart < ReportingStartDate)
            {
                periodStart = ReportingStartDate;
            }

            var periodEnd = today.AddDays(-1).Date;

            var emp1 = usersByEmail["emp1@zeitmanagement.local"];
            var emp2 = usersByEmail["emp2@zeitmanagement.local"];
            var emp3 = usersByEmail["emp3@zeitmanagement.local"];
            var emp4 = usersByEmail["emp4@zeitmanagement.local"];
            var emp5 = usersByEmail["emp5@zeitmanagement.local"];

            var reportUserIds = new[] { emp1.Id, emp2.Id, emp3.Id, emp4.Id };

            var historicTrackings = await context.Zeiterfassungen
                .Where(z => reportUserIds.Contains(z.BenutzerId)
                            && z.Startzeit.Date >= periodStart
                            && z.Startzeit.Date <= periodEnd)
                .ToListAsync();

            if (historicTrackings.Count > 0)
            {
                context.Zeiterfassungen.RemoveRange(historicTrackings);
                await context.SaveChangesAsync();
            }

            var activeTasks = await context.Aufgaben
                .Include(a => a.ZugewieseneBenutzer)
                .Include(a => a.Kunde)
                .Where(a => !a.IsArchived && a.KundeId.HasValue)
                .OrderBy(a => a.AufgabeId)
                .ToListAsync();

            if (activeTasks.Count == 0)
            {
                return;
            }

            var emp1ReportsForAutoTime = await context.Tagesberichte
                .Include(r => r.Eintraege)
                .Where(r => r.UserId == emp1.Id
                            && r.Datum >= periodStart
                            && r.Datum <= periodEnd
                            && r.Tagesstatus == Tagesbericht.StatusArbeitstag)
                .OrderBy(r => r.Datum)
                .ToListAsync();

            var autoTimeTargets = emp1ReportsForAutoTime
                .Where(r => r.Eintraege.All(e => e.Titel == SavedEntryMarkerTitle))
                .Take(2)
                .ToList();

            foreach (var report in autoTimeTargets)
            {
                var morningTask = PickTaskForUser(activeTasks, emp1.Id, 2);
                var afternoonTask = PickTaskForUser(activeTasks, emp1.Id, 3);

                var morning = new Zeiterfassung
                {
                    AufgabeId = morningTask.AufgabeId,
                    BenutzerId = emp1.Id,
                    TagesberichtId = report.Id,
                    Startzeit = report.Datum.Date.AddHours(8),
                    Endzeit = report.Datum.Date.AddHours(12),
                    IstAktiv = false,
                    IstPausiert = false,
                    IstUnterbrochen = false,
                    PauseGesamtMinuten = 0,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                var afternoon = new Zeiterfassung
                {
                    AufgabeId = afternoonTask.AufgabeId,
                    BenutzerId = emp1.Id,
                    TagesberichtId = report.Id,
                    Startzeit = report.Datum.Date.AddHours(12).AddMinutes(30),
                    Endzeit = report.Datum.Date.AddHours(16).AddMinutes(30),
                    IstAktiv = false,
                    IstPausiert = false,
                    IstUnterbrochen = false,
                    PauseGesamtMinuten = 0,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                context.Zeiterfassungen.Add(morning);
                context.Zeiterfassungen.Add(afternoon);
                await context.SaveChangesAsync();

                AddAutoTimeEntry(context, report, morning, morningTask, "Automatisch aus Zeiterfassung erzeugt.");
                AddAutoTimeEntry(context, report, afternoon, afternoonTask, "Automatisch aus Zeiterfassung erzeugt.");
                report.UpdatedAt = DateTime.UtcNow;
            }

            await context.SaveChangesAsync();

            var activeTodayTrackings = await context.Zeiterfassungen
                .Where(z => z.IstAktiv || z.IstUnterbrochen)
                .ToListAsync();
            if (activeTodayTrackings.Count > 0)
            {
                context.Zeiterfassungen.RemoveRange(activeTodayTrackings);
                await context.SaveChangesAsync();
            }

            var todayReports = await context.Tagesberichte
                .Where(r => new[] { emp1.Id, emp2.Id, emp3.Id, emp4.Id, emp5.Id }.Contains(r.UserId) && r.Datum.Date == today)
                .ToDictionaryAsync(r => r.UserId, r => r);

            async Task<int> EnsureTodayReportAsync(ApplicationUser user)
            {
                if (todayReports.TryGetValue(user.Id, out var existing))
                {
                    return existing.Id;
                }

                // Heutiger Tag kann ein Wochenende sein: dann kein Soll und keine vorbelegten Zeiten.
                var istArbeitstag = today.DayOfWeek switch
                {
                    DayOfWeek.Saturday => user.ArbeitetSamstag,
                    DayOfWeek.Sunday => user.ArbeitetSonntag,
                    _ => true
                };

                var report = new Tagesbericht
                {
                    Datum = today,
                    Tagesstatus = Tagesbericht.StatusArbeitstag,
                    Startzeit = istArbeitstag ? user.KernzeitStart : TimeSpan.Zero,
                    Endzeit = istArbeitstag ? user.KernzeitEnde : TimeSpan.Zero,
                    PauseMinuten = istArbeitstag ? Math.Max(30, user.StandardPauseMinuten) : 0,
                    SollArbeitszeitMinuten = istArbeitstag ? 480 : 0,
                    UserId = user.Id,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                context.Tagesberichte.Add(report);
                await context.SaveChangesAsync();
                todayReports[user.Id] = report;
                return report.Id;
            }

            var emp1TodayReportId = await EnsureTodayReportAsync(emp1);
            var emp2TodayReportId = await EnsureTodayReportAsync(emp2);
            var emp3TodayReportId = await EnsureTodayReportAsync(emp3);

            var task1 = PickTaskForUser(activeTasks, emp1.Id, 0);
            var task2 = PickTaskForUser(activeTasks, emp2.Id, 1);
            var task3 = PickTaskForUser(activeTasks, emp3.Id, 2);

            context.Zeiterfassungen.Add(new Zeiterfassung
            {
                AufgabeId = task1.AufgabeId,
                BenutzerId = emp1.Id,
                TagesberichtId = emp1TodayReportId,
                Startzeit = DateTime.Now.AddMinutes(-85),
                IstAktiv = true,
                IstPausiert = false,
                IstUnterbrochen = false,
                PauseGesamtMinuten = 0,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });

            context.Zeiterfassungen.Add(new Zeiterfassung
            {
                AufgabeId = task2.AufgabeId,
                BenutzerId = emp2.Id,
                TagesberichtId = emp2TodayReportId,
                Startzeit = DateTime.Now.AddHours(-2),
                IstAktiv = true,
                IstPausiert = true,
                PauseStartzeit = DateTime.Now.AddMinutes(-25),
                IstUnterbrochen = false,
                PauseGesamtMinuten = 10,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });

            context.Zeiterfassungen.Add(new Zeiterfassung
            {
                AufgabeId = task3.AufgabeId,
                BenutzerId = emp3.Id,
                TagesberichtId = emp3TodayReportId,
                Startzeit = DateTime.Now.AddHours(-4),
                Endzeit = null,
                IstAktiv = false,
                IstPausiert = false,
                IstUnterbrochen = true,
                UnterbrochenAm = DateTime.Now.AddMinutes(-50),
                PauseGesamtMinuten = 15,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });

            await context.SaveChangesAsync();
        }

        private static Tagesbericht CreateReport(ApplicationUser user, DateTime date, string status)
        {
            var isSpecial = status != Tagesbericht.StatusArbeitstag;
            return new Tagesbericht
            {
                Datum = date.Date,
                Titel = string.Empty,
                Inhalt = string.Empty,
                Startzeit = isSpecial ? new TimeSpan(8, 0, 0) : user.KernzeitStart,
                Endzeit = isSpecial ? new TimeSpan(16, 30, 0) : user.KernzeitEnde,
                PauseMinuten = Math.Max(30, user.StandardPauseMinuten),
                SollArbeitszeitMinuten = 480,
                Tagesstatus = status,
                UserId = user.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
        }

        private static IEnumerable<DateTime> BuildWorkingDays(DateTime periodStart, DateTime periodEnd, ApplicationUser user)
        {
            for (var day = periodStart.Date; day <= periodEnd.Date; day = day.AddDays(1))
            {
                var isWorkDay = day.DayOfWeek switch
                {
                    DayOfWeek.Monday => user.ArbeitetMontag,
                    DayOfWeek.Tuesday => user.ArbeitetDienstag,
                    DayOfWeek.Wednesday => user.ArbeitetMittwoch,
                    DayOfWeek.Thursday => user.ArbeitetDonnerstag,
                    DayOfWeek.Friday => user.ArbeitetFreitag,
                    DayOfWeek.Saturday => user.ArbeitetSamstag,
                    DayOfWeek.Sunday => user.ArbeitetSonntag,
                    _ => false
                };

                if (isWorkDay)
                {
                    yield return day;
                }
            }
        }

        private static Aufgabe PickTaskForUser(IReadOnlyList<Aufgabe> tasks, string userId, int offset)
        {
            var preferred = tasks
                .Where(t => t.ZugewiesenerBenutzerId == userId || t.ZugewieseneBenutzer.Any(u => u.Id == userId))
                .ToList();

            var pool = preferred.Count > 0 ? preferred : tasks.ToList();
            return pool[offset % pool.Count];
        }

        private static void AddManualEntry(
            ApplicationDbContext context,
            Tagesbericht report,
            Aufgabe task,
            DateTime from,
            DateTime to,
            string title,
            string description)
        {
            context.TagesberichtEintraege.Add(new TagesberichtEintrag
            {
                Tagesbericht = report,
                KundeId = task.KundeId!.Value,
                AufgabeId = task.AufgabeId,
                Titel = title,
                Beschreibung = description,
                Von = from,
                Bis = to,
                DauerMinuten = (int)Math.Round((to - from).TotalMinutes),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        private static void AddSavedMarkerEntry(ApplicationDbContext context, Tagesbericht report, int customerId)
        {
            context.TagesberichtEintraege.Add(new TagesberichtEintrag
            {
                Tagesbericht = report,
                KundeId = customerId,
                AufgabeId = null,
                Titel = SavedEntryMarkerTitle,
                Beschreibung = "Systemmarker für gespeicherten Tagesbericht.",
                Von = report.Datum.Date,
                Bis = report.Datum.Date,
                DauerMinuten = 0,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        private static void AddAutoStatusEntry(ApplicationDbContext context, Tagesbericht report, int customerId, int? internalTaskId, string status)
        {
            var from = report.Datum.Date.AddHours(8);
            var to = report.Datum.Date.AddHours(16);

            context.TagesberichtEintraege.Add(new TagesberichtEintrag
            {
                Tagesbericht = report,
                KundeId = customerId,
                AufgabeId = internalTaskId,
                Titel = $"{AutoStatusEntryPrefix} {status}",
                Beschreibung = status,
                Von = from,
                Bis = to,
                DauerMinuten = 480,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        private static void AddAutoBookingEntry(ApplicationDbContext context, Tagesbericht report, int customerId, int? internalTaskId, int minutes)
        {
            var from = report.Datum.Date.AddHours(15).AddMinutes(30);
            var to = from.AddMinutes(minutes);

            context.TagesberichtEintraege.Add(new TagesberichtEintrag
            {
                Tagesbericht = report,
                KundeId = customerId,
                AufgabeId = internalTaskId,
                Titel = $"{AutoBookingEntryPrefix} Automatisch ergänzt",
                Beschreibung = $"Automatisch ergänzt: {minutes / 60:00}:{minutes % 60:00} fehlende Buchungszeit.",
                Von = from,
                Bis = to,
                DauerMinuten = minutes,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        private static void AddAutoTimeEntry(
            ApplicationDbContext context,
            Tagesbericht report,
            Zeiterfassung tracking,
            Aufgabe task,
            string description)
        {
            context.TagesberichtEintraege.Add(new TagesberichtEintrag
            {
                TagesberichtId = report.Id,
                KundeId = task.KundeId!.Value,
                AufgabeId = task.AufgabeId,
                Titel = $"{AutoTimeEntryPrefix} #{tracking.ZeiterfassungId} {task.Titel}",
                Beschreibung = description,
                Von = tracking.Startzeit,
                Bis = tracking.Endzeit ?? tracking.Startzeit,
                DauerMinuten = Math.Max(0, (int)Math.Round(((tracking.Endzeit ?? tracking.Startzeit) - tracking.Startzeit).TotalMinutes) - tracking.PauseGesamtMinuten),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        private static void SeedSecondaryUserReports(
            ApplicationDbContext context,
            ApplicationUser user,
            IReadOnlyList<Aufgabe> activeTasks,
            int internalCustomerId,
            int? internalTaskId,
            DateTime periodEnd,
            int dayCount,
            string specialStatus)
        {
            var days = BuildWorkingDays(periodEnd.AddDays(-28), periodEnd, user)
                .OrderByDescending(d => d)
                .Take(dayCount)
                .OrderBy(d => d)
                .ToList();

            if (days.Count == 0)
            {
                return;
            }

            for (var i = 0; i < days.Count; i++)
            {
                var day = days[i];

                if (i == days.Count - 1)
                {
                    // gezielter offener Tag (Entwurf) für Management-Ansicht
                    var draftReport = CreateReport(user, day, Tagesbericht.StatusArbeitstag);
                    context.Tagesberichte.Add(draftReport);
                    continue;
                }

                if (i == 1)
                {
                    var special = CreateReport(user, day, specialStatus);
                    context.Tagesberichte.Add(special);
                    AddAutoStatusEntry(context, special, internalCustomerId, internalTaskId, specialStatus);
                    AddSavedMarkerEntry(context, special, internalCustomerId);
                    continue;
                }

                var report = CreateReport(user, day, Tagesbericht.StatusArbeitstag);
                context.Tagesberichte.Add(report);

                var task = PickTaskForUser(activeTasks, user.Id, i + 1);
                AddManualEntry(context, report, task, day.AddHours(8), day.AddHours(12),
                    "Bearbeitung Kundenaufgabe", "Anforderung umgesetzt und Ergebnisse dokumentiert.");
                AddManualEntry(context, report, task, day.AddHours(12).AddMinutes(30), day.AddHours(16).AddMinutes(30),
                    "Abschluss und Übergabe", "Abschlussprüfung durchgeführt und Übergabe vorbereitet.");
                AddSavedMarkerEntry(context, report, internalCustomerId);
            }
        }

        private static async Task<Aufgabe?> EnsureInternalTaskAsync(ApplicationDbContext context, int internalCustomerId)
        {
            var task = await context.Aufgaben
                .FirstOrDefaultAsync(a => a.KundeId == internalCustomerId && a.Titel == InternalTaskTitle);

            if (task != null)
            {
                if (task.IsArchived)
                {
                    task.IsArchived = false;
                    task.ArchivedAt = null;
                }

                task.Status = Aufgabe.StatusFertig;
                task.ErledigtAm ??= DateTime.UtcNow;
                return task;
            }

            task = new Aufgabe
            {
                Titel = InternalTaskTitle,
                Beschreibung = "Automatisch für interne Tagesbericht-Status und Systembuchungen.",
                Prioritaet = "Niedrig",
                Status = Aufgabe.StatusFertig,
                ErledigtAm = DateTime.UtcNow,
                Erstellungsdatum = DateTime.Now,
                KundeId = internalCustomerId,
                IsArchived = false
            };

            context.Aufgaben.Add(task);
            await context.SaveChangesAsync();
            return task;
        }

        private static async Task EnsureCommentsAsync(ApplicationDbContext context, IReadOnlyDictionary<string, ApplicationUser> usersByEmail)
        {
            var commentSeeds = new[]
            {
                (TaskTitle: "Datenschnittstelle ERP prüfen", Author: "emp1@zeitmanagement.local", Text: "Fehlerbild nachgestellt, Ursache liegt im Mapping der Kostenstellen."),
                (TaskTitle: "Datenschnittstelle ERP prüfen", Author: "man1@zeitmanagement.local", Text: "Bitte nach Korrektur einen erneuten Import mit dem Fachbereich abstimmen."),
                (TaskTitle: "Digitale Signaturen einführen", Author: "emp2@zeitmanagement.local", Text: "Zertifikate für die Pilotgruppe sind vorbereitet, Freigabe steht aus."),
                (TaskTitle: "Benutzerrechte Prüfung Einkauf", Author: "emp3@zeitmanagement.local", Text: "Rollenmatrix wurde aktualisiert und zur Prüfung bereitgestellt."),
                (TaskTitle: "Mietvertrag-Archiv digitalisieren", Author: "emp4@zeitmanagement.local", Text: "Die ersten drei Ordner sind vollständig erfasst und verschlagwortet.")
            };

            var taskTitles = commentSeeds.Select(c => c.TaskTitle).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var tasks = await context.Aufgaben
                .Where(a => taskTitles.Contains(a.Titel) && !a.IsArchived)
                .ToDictionaryAsync(a => a.Titel, StringComparer.OrdinalIgnoreCase);

            foreach (var seed in commentSeeds)
            {
                if (!tasks.TryGetValue(seed.TaskTitle, out var task) || !usersByEmail.TryGetValue(seed.Author, out var author))
                {
                    continue;
                }

                var exists = await context.Kommentare
                    .AnyAsync(k => k.AufgabeId == task.AufgabeId && k.BenutzerId == author.Id && k.Inhalt == seed.Text);

                if (!exists)
                {
                    context.Kommentare.Add(new Kommentar
                    {
                        AufgabeId = task.AufgabeId,
                        BenutzerId = author.Id,
                        Inhalt = seed.Text,
                        Erstellungsdatum = DateTime.Now.AddMinutes(-10)
                    });
                }
            }

            await context.SaveChangesAsync();
        }

        private static async Task EnsureNotificationsAsync(
            ApplicationDbContext context,
            INotificationService notificationService,
            IReadOnlyDictionary<string, ApplicationUser> usersByEmail)
        {
            var tasks = await context.Aufgaben.Where(a => !a.IsArchived).OrderBy(a => a.AufgabeId).Take(6).ToListAsync();
            if (tasks.Count == 0)
            {
                return;
            }

            var manager = usersByEmail["man1@zeitmanagement.local"];
            var employee = usersByEmail["emp1@zeitmanagement.local"];

            await notificationService.NotifyUsersAsync(
                [employee.Id],
                new NotificationCreateRequest
                {
                    Titel = "Neue Aufgabenzuweisung",
                    Nachricht = $"Dir wurde die Aufgabe '{tasks[0].Titel}' zugewiesen.",
                    Typ = "Zuweisung",
                    AufgabeId = tasks[0].AufgabeId,
                    LinkUrl = $"/Aufgaben/Details/{tasks[0].AufgabeId}",
                    EreignisSchluessel = "assign-employee-1"
                });

            await notificationService.NotifyUsersAsync(
                [manager.Id],
                new NotificationCreateRequest
                {
                    Titel = "Kommentar durch Mitarbeiter",
                    Nachricht = $"Zur Aufgabe '{tasks[1].Titel}' wurde ein neuer Kommentar erfasst.",
                    Typ = "Kommentar",
                    AufgabeId = tasks[1].AufgabeId,
                    LinkUrl = $"/Aufgaben/Details/{tasks[1].AufgabeId}",
                    EreignisSchluessel = "comment-manager-1"
                });

            await notificationService.NotifyRolesAsync(
                [RoleNames.Admin, RoleNames.Manager],
                new NotificationCreateRequest
                {
                    Titel = "Statusänderung durch Mitarbeiter",
                    Nachricht = $"Aufgabe '{tasks[2].Titel}' wurde auf In Bearbeitung gesetzt.",
                    Typ = "Statuswechsel",
                    AufgabeId = tasks[2].AufgabeId,
                    LinkUrl = $"/Aufgaben/Details/{tasks[2].AufgabeId}",
                    EreignisSchluessel = "status-change-management-1"
                });

            var managerNotifications = await notificationService.GetLatestForUserAsync(manager.Id, 5);
            var managerUnread = managerNotifications.FirstOrDefault(n => !n.Gelesen);
            if (managerUnread != null)
            {
                await notificationService.MarkAsReadAsync(managerUnread.Id, manager.Id);
            }

            var employeeNotifications = await notificationService.GetLatestForUserAsync(employee.Id, 5);
            var employeeUnread = employeeNotifications.FirstOrDefault(n => !n.Gelesen);
            if (employeeUnread != null)
            {
                await notificationService.MarkAsReadAsync(employeeUnread.Id, employee.Id);
            }
        }
    }
}
