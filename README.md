# ZeitmanagementTool

**Webbasierte Zeiterfassung, Aufgabenverwaltung und Tagesberichte für kleine Teams.**

Ersetzt einen Prozess aus Excel-Tabellen und E-Mail-Zurufen durch eine integrierte Anwendung mit rollenbasiertem Rechtekonzept. Entstanden als IHK-Abschlussprojekt (Fachinformatiker Anwendungsentwicklung, 2026) in 80 Projektstunden.

C# · ASP.NET Core MVC (.NET 8) · EF Core / MySQL · SignalR · Identity · Docker

<!-- SCREENSHOT: Aufgaben-Board oder Dashboard. Ersetzen durch:
     ![Aufgabenübersicht](docs/screenshots/aufgaben.png) -->

📄 **[Vollständige Projektdokumentation (PDF)](docs/IHK_Projektdokumentation_ZeitmanagementTool.pdf)** — Analyse, Entwurf, Implementierung, Test, Soll-Ist-Vergleich.

---

## Funktionen

- **Aufgabenverwaltung** — Anlegen, Zuweisen (auch an mehrere Bearbeiter), Status-Workflow, Priorität, Fälligkeit, Kundenbezug, Kommentare
- **Zeiterfassung** — Start / Pause / Fortsetzen / Stopp mit sekundengenauer Pausensummierung und Konflikterkennung bei Überschneidungen
- **Tagesberichte** — automatische Generierung aus der Zeiterfassung (Auto-Booking) inklusive Kalender- und Markerlogik
- **Benachrichtigungen** — Live-Updates über SignalR bei Kommentaren, Zuweisungen und Statusänderungen
- **Benutzer- und Rollenverwaltung** — Admin / Manager / Employee, Rechteprüfung zweistufig: `Authorize`-Attribute plus Objektprüfung im Controller
- **Soft-Archivierung** — Archivieren und Wiederherstellen statt Löschen, damit Vorgänge nachvollziehbar bleiben

## Architektur

Klare Schichtung: Controller → Services → EF-Core-Datenzugriff, mit eigenen ViewModels und ViewComponents statt durchgereichter Entitäten. Die fachlich interessanten Teile stecken in den Services — Konfliktprüfung der Zeiterfassung, Aufgaben-Archivierung, Benachrichtigungsverteilung.

| Bereich | Technologie |
|---|---|
| Framework | ASP.NET Core MVC (.NET 8, LTS) |
| Datenbank | MySQL 8 via EF Core (Pomelo), Code-First-Migrationen |
| Authentifizierung | ASP.NET Core Identity (PBKDF2, Lockout nach Fehlversuchen) |
| Echtzeit | SignalR |
| Frontend | Razor Views, Bootstrap 5 |
| Betrieb | Docker / docker compose, alternativ SQLite-Modus |

Migrationen werden beim Anwendungsstart automatisch angewendet.

## Schnellstart

```bash
cp .env.example .env   # Passwörter eintragen
docker compose up --build
```

Danach läuft die Anwendung auf <http://localhost:8080>. Beim ersten Start werden Datenbank migriert, Rollen und Admin angelegt und (per `SEED_PRESENTATION_DATA=true`) fiktive Vorführdaten erzeugt.

**Demo-Zugänge** (nur fiktive Daten):

| Rolle | Login | Passwort |
|---|---|---|
| Admin | `admin@zeitmanagement.local` | `Admin123!` |
| Manager | `man1@zeitmanagement.local` | `Manager123!` |
| Mitarbeiter | `emp1@zeitmanagement.local` | `Employe123!` |

Für alles außer lokalen Demos: Admin-Passwort über `ADMIN_PASSWORD` bzw. `IdentitySeed__AdminPassword` setzen.

<details>
<summary><b>Start ohne Docker</b></summary>

1. MySQL 8 bereitstellen, leere Datenbank `zeitmanagementdb` anlegen
2. Verbindungszeichenfolge über User Secrets setzen (nicht in `appsettings.json`):

```bash
cd ZeitmanagementTool
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "server=localhost;port=3306;database=zeitmanagementdb;user=...;password=..."
dotnet run
```

</details>

<details>
<summary><b>Demo-Hosting im SQLite-Modus (ohne Datenbankserver)</b></summary>

Für eine öffentliche Demo ohne eigenen DB-Server läuft die Anwendung mit SQLite — eine Datei statt MySQL, ein einziger Container, keine laufenden Kosten:

| Umgebungsvariable | Wert |
|---|---|
| `Database__Provider` | `sqlite` |
| `SeedPresentationData` | `true` |

Im SQLite-Modus wird das Schema beim Start direkt aus dem Modell erzeugt; die EF-Migrationen sind MySQL-spezifisch. Auf Gratis-Hostern mit flüchtigem Dateisystem gehen Änderungen beim Neustart verloren — für eine Vorführinstanz ist das gewollt: Jeder Start beginnt mit frischen, fiktiven Daten.

**Beispiel Render.com (Free-Tier):** neues Web Service aus dem Repo, Runtime „Docker“, die beiden Variablen oben setzen. Die Free-Instanz schläft nach ca. 15 Minuten Inaktivität ein; der erste Aufruf danach dauert bis zu einer Minute.

</details>

<details>
<summary><b>Konfiguration</b></summary>

Alle Werte lassen sich per Umgebungsvariable überschreiben (ASP.NET-Konvention, `__` als Trenner):

| Variable | Bedeutung |
|---|---|
| `ConnectionStrings__DefaultConnection` | MySQL-Verbindungszeichenfolge |
| `IdentitySeed__AdminEmail` / `IdentitySeed__AdminPassword` | Zugang des automatisch angelegten Admins |
| `SeedPresentationData` | `true` = fiktive Vorführdaten beim Start anlegen |
| `Database__Provider` | `mysql` (Standard) oder `sqlite` |
| `ConnectionStrings__SqliteConnection` | SQLite-Datei, Standard `Data Source=zeitmanagement.db` |

Die `appsettings.json` enthält bewusst nur Platzhalter — echte Zugangsdaten gehören in User Secrets, Umgebungsvariablen oder eine nicht eingecheckte `.env`.

</details>

## Rechtliches

© Rolands Burmberger. Entstanden als IHK-Abschlussprojekt; die Nutzungsrechte liegen beim Autor. Alle in den Vorführdaten enthaltenen Personen, Firmen und Vorgänge sind frei erfunden.
