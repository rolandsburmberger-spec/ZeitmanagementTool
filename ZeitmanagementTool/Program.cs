using System.Globalization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using ZeitmanagementTool.Configuration;
using ZeitmanagementTool.Data;
using ZeitmanagementTool.Hubs;
using ZeitmanagementTool.Models;
using ZeitmanagementTool.Services;

// Config-Hot-Reload deaktivieren: Für jede appsettings*.json legt der Host sonst einen
// FileSystemWatcher an. Container-Hosts (z. B. Render) haben enge inotify-Limits pro Host —
// das lässt den Prozess schon in CreateBuilder abstürzen. Im Betrieb wird Hot-Reload nicht benötigt.
args = args.Append("--hostBuilder:reloadConfigOnChange=false").ToArray();

// Builder für die Webanwendung erstellen, um Services zu registrieren und die Middleware Pipeline(app.UseHttpsRedirection() bis app.MapControllerRoute()) zu konfigurieren.
var builder = WebApplication.CreateBuilder(args);

// MVC + Views registrieren; deutsche Standardtexte für Validierungsmeldungen ohne explizite ErrorMessage
builder.Services.AddControllersWithViews(options =>
{
    options.ModelMetadataDetailsProviders.Add(new ZeitmanagementTool.Configuration.GermanValidationMetadataProvider());
    options.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(_ => "Dieses Feld ist erforderlich.");
    options.ModelBindingMessageProvider.SetMissingBindRequiredValueAccessor(field => $"Das Feld '{field}' fehlt.");
    options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((value, field) => $"Der Wert '{value}' ist für das Feld '{field}' ungültig.");
    options.ModelBindingMessageProvider.SetUnknownValueIsInvalidAccessor(field => $"Der Wert für das Feld '{field}' ist ungültig.");
    options.ModelBindingMessageProvider.SetValueIsInvalidAccessor(value => $"Der Wert '{value}' ist ungültig.");
});
builder.Services.AddSignalR();

// Datenbank-Provider: "mysql" (Standard) für den regulären Betrieb,
// "sqlite" für Demo-Hosting ohne eigenen Datenbankserver (Konfiguration Database:Provider bzw. Umgebungsvariable Database__Provider)
var databaseProvider = builder.Configuration.GetValue<string>("Database:Provider") ?? "mysql";
var useSqlite = databaseProvider.Equals("sqlite", StringComparison.OrdinalIgnoreCase);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    if (useSqlite)
    {
        var sqliteConnection = builder.Configuration.GetConnectionString("SqliteConnection") ?? "Data Source=zeitmanagement.db";
        options.UseSqlite(sqliteConnection);
    }
    else
    {
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString));
    }
});

// Identity inkl. Passwortregeln aktivieren
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredLength = 8;

        // Brute-Force-Schutz: Temporäre Kontosperre nach wiederholten Fehlversuchen.
        // Fünf Fehlversuche sperren den Account für fünf Minuten. Die Zählung wird bei erfolgreicher Anmeldung zurückgesetzt.
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<ApplicationUserClaimsPrincipalFactory>();

// Login-/Fehlerpfade für geschützte Bereiche
builder.Services.ConfigureApplicationCookie(options =>
{
    // Wenn nicht eingeloggt, weiterleiten zur Login-Seite. Bei fehlenden Berechtigungen zur AccessDenied-Seite.
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

// Optionen (Options Pattern) für den Identity Datenseeder aus der Konfiguration laden
// Für Seed Admin Email/Passwort bzw Admin wird automatisch angelegt (siehe IdentityDataSeeder)
builder.Services.Configure<IdentitySeedOptions>(
    builder.Configuration.GetSection(IdentitySeedOptions.SectionName));

builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IAufgabenArchivService, AufgabenArchivService>();
builder.Services.AddScoped<ZeiterfassungKonfliktService>();
builder.Services.AddScoped<ZeiterfassungAbschlussService>();

// Hier wird aus dem vorher konfigurierten builder die fertige Anwendung erstellt
// Vorher wurden Services registriert, DB konfiguriert, Identity aktiviert, etc. Jetzt wird die App gebaut und die Middleware-Pipeline definiert.
var app = builder.Build();

// Migrationen beim Start anwenden.
// Beim Start der Anwendung wird ein ServiceScope erstellt, damit auf registrierte Services zugegriffen werden kann
using (var scope = app.Services.CreateScope())
{
    // holt den ApplicationDbContext aus dem Dependency-Injection-Container, damit die Migrationen angewendet werden können
    // Praktisch weil so sichergestellt wird, dass die Datenbank immer auf dem neuesten Stand ist, wenn die Anwendung startet (z.B. nach einem Update mit neuen Migrationen)
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    if (useSqlite)
    {
        // Die vorhandenen Migrationen sind MySQL-spezifisch; im SQLite-Demo-Modus wird das Schema direkt aus dem Modell erzeugt.
        await dbContext.Database.EnsureCreatedAsync();
    }
    else
    {
        await dbContext.Database.MigrateAsync();
    }
}

// Rollen + Standard-Admin sicherstellen
// Initialisiert beim Start Rollen und einen Standard-Admin.
await IdentityDataSeeder.SeedAsync(app.Services);

await AufgabeStatusDataNormalizer.NormalizeAsync(app.Services);

// Vorführdaten auch außerhalb von Development seedbar (z. B. für eine öffentlich gehostete Demo),
// steuerbar über die Konfiguration: "SeedPresentationData": true bzw. Umgebungsvariable SeedPresentationData=true
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("SeedPresentationData"))
{
    await PresentationDataSeeder.SeedAsync(app.Services);
}

// Hinter einem TLS-terminierenden Proxy (z. B. Render, Nginx) sieht die App nur HTTP.
// X-Forwarded-Proto/-For herstellen, damit HTTPS-Redirect, Cookies und Links das
// richtige Schema verwenden. KnownNetworks/-Proxies werden geleert, weil die Proxy-IP
// der Plattform nicht vorab bekannt ist (App nutzt Client-IPs nicht sicherheitsrelevant).
// Einheitlich deutsche Kultur für Datums-/Zahlenformate (z. B. Wochentagsnamen wie "Samstag").
var germanCulture = new CultureInfo("de-DE");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(germanCulture),
    SupportedCultures = [germanCulture],
    SupportedUICultures = [germanCulture]
});

var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeaders.KnownNetworks.Clear();
forwardedHeaders.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeaders);

if (!app.Environment.IsDevelopment())
{
    // Bei Fehlern wird die Fehlerseite unter /Home/Error angezeigt
    app.UseExceptionHandler("/Home/Error");
    // HSTS (HTTP Strict Transport Security) aktivieren, damit Browser nur über HTTPS verbinden. In Produktion wichtig für Sicherheit
    app.UseHsts();
}

// Eigene Seite für 404 & Co. statt der nackten Browser-Fehlerseite –
// mit Navigation, damit der Nutzer nicht in einer Sackgasse landet.
app.UseStatusCodePagesWithReExecute("/Home/Fehlerstatus", "?code={0}");

// Alle HTTP-Anfragen werden automatisch auf HTTPS umgeleitet, damit die Verbindung sicher ist
app.UseHttpsRedirection();
// Statische Dateien (CSS, JS, Bilder) werden direkt aus dem wwwroot-Ordner geliefert
app.UseStaticFiles();
// Routing System aktivieren, damit die Anfragen an die richtigen Controller/Actions weitergeleitet werden können
app.UseRouting();

// Prüft, ob der Benutzer authentifiziert ist (eingeloggt) und ob er die nötigen Berechtigungen hat, um auf bestimmte Bereiche zuzugreifen. Wichtig für geschützte Seiten.
app.UseAuthentication();
app.UseAuthorization();

// Standardroute für Controller-basierte Navigation
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapHub<BenachrichtigungHub>("/hubs/benachrichtigungen");

// Startet die Webanwendung und beginnt, HTTP-Anfragen zu akzeptieren. Ab hier läuft die App und reagiert auf Benutzeranfragen.
app.Run();
