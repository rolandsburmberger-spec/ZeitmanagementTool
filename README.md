# ZeitmanagementTool

Webbasierte Zeiterfassungs- und Aufgabenverwaltung — entstanden als IHK-Abschlussprojekt (Fachinformatiker Anwendungsentwicklung, 2026) im Rahmen von 80 Projektstunden.

Die Anwendung ersetzt einen Prozess aus Excel-Tabellen und E-Mail-Zurufen durch eine integrierte Lösung: Aufgaben, Zeiterfassung, Tagesberichte und Team-Kommunikation in einer Web-Anwendung mit rollenbasiertem Rechtekonzept.

## Funktionen

- **Aufgabenverwaltung** — Anlegen, Zuweisen (auch an mehrere Bearbeiter), Status-Workflow, Priorität, Fälligkeit, Kundenbezug, Kommentare
- **Zeiterfassung** — Start / Pause / Fortsetzen / Stopp mit sekundengenauer Pausensummierung und Konflikterkennung
- **Tagesberichte** — automatische Generierung aus der Zeiterfassung (Auto-Booking) inkl. Kalender- und Markerlogik
- **Benachrichtigungen** — Live-Updates über SignalR bei Kommentaren, Zuweisungen und Statusänderungen
- **Benutzer- & Rollenverwaltung** — Rollen Admin / Manager / Employee, Rechteprüfung zweistufig (Authorize-Attribute plus Objektprüfungen)
- **Soft-Archivierung** — Archivieren und Wiederherstellen statt Löschen, für Nachvollziehbarkeit

## Technik

| Bereich | Technologie |
|---|---|
| Framework | ASP.NET Core MVC (.NET 8, LTS) |
| Datenbank | MySQL 8 via EF Core (Pomelo), Code-First-Migrationen |
| Authentifizierung | ASP.NET Core Identity (PBKDF2-Hashing, Lockout nach Fehlversuchen) |
| Echtzeit | SignalR |
| Frontend | Razor Views, Bootstrap 5 |

Architektur: klare Schichtung aus Controllern, Services (u. a. Zeiterfassungs-Konfliktprüfung, Aufgaben-Archivierung, Benachrichtigungen), ViewModels/ViewComponents und EF-Core-Datenzugriff. Migrationen werden beim Anwendungsstart automatisch angewendet.

## Schnellstart mit Docker

```bash
cp .env.example .env   # Passwörter eintragen
docker compose up --build
```

Danach läuft die Anwendung auf <http://localhost:8080>. Beim ersten Start werden die Datenbank migriert, Rollen und ein Admin angelegt sowie (per `SEED_PRESENTATION_DATA=true`) fiktive Vorführdaten erzeugt.

**Demo-Zugänge** (nur fiktive Daten):

| Rolle | Login | Passwort |
|---|---|---|
| Admin | `admin@zeitmanagement.local` | `Admin123!` |
| Manager | `man1@zeitmanagement.local` | `Manager123!` |
| Mitarbeiter | `emp1@zeitmanagement.local` | `Employe123!` |

Für alles außer lokalen Demos: Admin-Passwort über die Umgebungsvariable `ADMIN_PASSWORD` bzw. `IdentitySeed__AdminPassword` setzen.

## Kostenloses Demo-Hosting (SQLite-Modus)

Für eine öffentliche Demo ohne eigenen Datenbankserver kann die Anwendung mit SQLite laufen — eine Datei statt MySQL, ein einziger Container, keine laufenden Kosten:

| Umgebungsvariable | Wert |
|---|---|
| `Database__Provider` | `sqlite` |
| `SeedPresentationData` | `true` |

Im SQLite-Modus wird das Schema beim Start direkt aus dem Modell erzeugt (die EF-Migrationen sind MySQL-spezifisch). Auf Gratis-Hostern mit flüchtigem Dateisystem (z. B. Render Free) gehen Änderungen beim Neustart verloren — für eine Vorführinstanz ist das gewollt: Jeder Start beginnt mit frischen, fiktiven Vorführdaten.

**Beispiel Render.com (Free-Tier):** neues „Web Service" aus dem Repo, Runtime „Docker", die beiden Umgebungsvariablen oben setzen — fertig. Die Free-Instanz legt sich nach ca. 15 Minuten Inaktivität schlafen; der erste Aufruf danach dauert dann bis zu einer Minute.

## Manueller Start (ohne Docker)

1. MySQL 8 bereitstellen und eine leere Datenbank `zeitmanagementdb` anlegen
2. Verbindungszeichenfolge setzen — empfohlen über User Secrets statt `appsettings.json`:

   ```bash
   cd ZeitmanagementTool
   dotnet user-secrets init
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "server=localhost;port=3306;database=zeitmanagementdb;user=...;password=..."
   dotnet run
   ```

## Konfiguration

Alle Werte lassen sich per Umgebungsvariable überschreiben (ASP.NET-Konvention, `__` als Trenner):

| Variable | Bedeutung |
|---|---|
| `ConnectionStrings__DefaultConnection` | MySQL-Verbindungszeichenfolge |
| `IdentitySeed__AdminEmail` / `IdentitySeed__AdminPassword` | Zugang des automatisch angelegten Admins |
| `SeedPresentationData` | `true` = fiktive Vorführdaten beim Start anlegen |
| `Database__Provider` | `mysql` (Standard) oder `sqlite` (Demo ohne DB-Server) |
| `ConnectionStrings__SqliteConnection` | SQLite-Datei, Standard `Data Source=zeitmanagement.db` |

Die `appsettings.json` enthält bewusst nur Platzhalter — echte Zugangsdaten gehören in User Secrets, Umgebungsvariablen oder eine `.env` (nicht eingecheckt).

## Projektdokumentation

Die vollständige IHK-Projektdokumentation (Analyse, Entwurf, Implementierung, Test, Soll-Ist-Vergleich) liegt unter [docs/IHK_Projektdokumentation_ZeitmanagementTool.pdf](docs/IHK_Projektdokumentation_ZeitmanagementTool.pdf).

## Rechtliches

© Rolands Burmberger. Entstanden als IHK-Abschlussprojekt; die Nutzungsrechte liegen beim Autor. Alle in den Vorführdaten enthaltenen Personen, Firmen und Vorgänge sind frei erfunden.
