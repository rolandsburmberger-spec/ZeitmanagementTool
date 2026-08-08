using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Data;
using ZeitmanagementTool.Models;

namespace ZeitmanagementTool.Data
{
    // Zentrale Datenbankkontextklasse, die sowohl Identity- als auch Anwendungsdaten verwaltet. Erbt von IdentityDbContext, um die Identity-Tabellen zu integrieren (Users, Roles, UserRoles...)
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole, string>
    {
        // Konstruktor, der die DbContextOptions an die Basisklasse weitergibt. Diese Optionen werden in Program.cs konfiguriert (z.B. MySQL-Verbindungsstring).
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // DbSets für die Anwendungsentitäten, in EF Core sind dies die Tabellen, die in der Datenbank erstellt werden. Identity-Tabellen (AspNetUsers, AspNetRoles, etc.) werden automatisch durch die Vererbung von IdentityDbContext bereitgestellt.
        public DbSet<Rolle> Rollen => Set<Rolle>();
        public DbSet<Benutzer> Benutzer => Set<Benutzer>();
        public DbSet<Aufgabe> Aufgaben => Set<Aufgabe>(); 
        public DbSet<Kunde> Kunden => Set<Kunde>();
        public DbSet<Tagesbericht> Tagesberichte => Set<Tagesbericht>();
        public DbSet<TagesberichtEintrag> TagesberichtEintraege => Set<TagesberichtEintrag>();
        public DbSet<Zeiterfassung> Zeiterfassungen => Set<Zeiterfassung>();
        public DbSet<Kommentar> Kommentare => Set<Kommentar>();
        public DbSet<Benachrichtigung> Benachrichtigungen => Set<Benachrichtigung>();

        // Datenbankregeln und Beziehungen zwischen den Entitäten definieren. Hier werden z.B. Löschverhalten, Fremdschlüsselbeziehungen und Feldbegrenzungen festgelegt.
        // Klassen wie ApplicationUser, Rolle, Aufgabe, Kunde, Tagesbericht, TagesberichtEintrag, Zeiterfassung und Kommentar werden hier konfiguriert, um sicherzustellen, dass die Datenintegrität gewahrt bleibt (z.B. keine Löschung von Kunden mit offenen Aufgaben).
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Zuerst die Basiskonfiguration von IdentityDbContext aufrufen, damit die Identity-Tabellen korrekt eingerichtet werden, bevor wir unsere eigenen Regeln hinzufügen.  
            base.OnModelCreating(modelBuilder);

            // Zusätzliche Feldbegrenzung für Identity-Benutzerprofil.
            modelBuilder.Entity<ApplicationUser>()
                .Property(u => u.Vorname)
                .HasMaxLength(100);

            modelBuilder.Entity<ApplicationUser>()
                .Property(u => u.Nachname)
                .HasMaxLength(100);

            // Eigene Rollen-/Benutzer-Relation (Legacy-Bereich), Löschen wird unterbunden.
            modelBuilder.Entity<Rolle>()
                .HasMany(r => r.Benutzer)
                .WithOne(b => b.Rolle)
                .HasForeignKey(b => b.RolleId)
                .OnDelete(DeleteBehavior.Restrict);

            // Legacy-Beziehung: Benutzer.ZugewieseneAufgaben → BenutzerId shadow-FK. Die DB-Spalte ist
            // INT NULL. Die Shadow-Property muss explizit als int? deklariert werden, sonst leitet EF Core
            // den Typ vom Principal-Key (Benutzer.BenutzerId = int) ab und erzeugt einen Reader mit
            // GetInt32, der bei NULL-Werten eine InvalidCastException wirft.
            modelBuilder.Entity<Aufgabe>()
                .Property<int?>("BenutzerId");

            modelBuilder.Entity<Benutzer>()
                .HasMany(b => b.ZugewieseneAufgaben)
                .WithOne()
                .HasForeignKey("BenutzerId")
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            // Aufgaben behalten Historie, auch wenn Benutzer gelöscht werden.
            modelBuilder.Entity<Aufgabe>()
                .HasOne(a => a.ErstelltVonBenutzer)
                .WithMany()
                .HasForeignKey(a => a.ErstelltVonBenutzerId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Aufgabe>()
                .HasOne(a => a.ZugewiesenerBenutzer)
                .WithMany()
                .HasForeignKey(a => a.ZugewiesenerBenutzerId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Aufgabe>()
                .HasMany(a => a.ZugewieseneBenutzer)
                .WithMany()
                .UsingEntity<Dictionary<string, object>>(
                    "AufgabeZuweisung",
                    j => j
                        .HasOne<ApplicationUser>()
                        .WithMany()
                        .HasForeignKey("BenutzerId")
                        .OnDelete(DeleteBehavior.Cascade),
                    j => j
                        .HasOne<Aufgabe>()
                        .WithMany()
                        .HasForeignKey("AufgabeId")
                        .OnDelete(DeleteBehavior.Cascade),
                    j =>
                    {
                        j.HasKey("AufgabeId", "BenutzerId");
                        j.ToTable("AufgabeZuweisungen");
                    });

            // Mit-Ersteller (zusätzliche Manager) - werden wie Ersteller behandelt.
            modelBuilder.Entity<Aufgabe>()
                .HasMany(a => a.MitErsteller)
                .WithMany()
                .UsingEntity<Dictionary<string, object>>(
                    "AufgabeMitErsteller",
                    j => j
                        .HasOne<ApplicationUser>()
                        .WithMany()
                        .HasForeignKey("BenutzerId")
                        .OnDelete(DeleteBehavior.Cascade),
                    j => j
                        .HasOne<Aufgabe>()
                        .WithMany()
                        .HasForeignKey("AufgabeId")
                        .OnDelete(DeleteBehavior.Cascade),
                    j =>
                    {
                        j.HasKey("AufgabeId", "BenutzerId");
                        j.ToTable("AufgabeMitErsteller");
                    });

            // Kunde darf nicht gelöscht werden, solange Aufgaben darauf verweisen.
            // KundeId traegt [Required] fuer die UI-Validierung; fuer EF Core muss die Spalte jedoch
            // explizit als nullable markiert werden, da historische Zeilen NULL enthalten. Ohne diesen
            // Override interpretiert EF das [Required]-Attribut als NOT-NULL-Semantik und erzeugt einen
            // GetInt32-Reader, der bei NULL-Zeilen eine InvalidCastException wirft.
            modelBuilder.Entity<Aufgabe>()
                .Property(a => a.KundeId)
                .IsRequired(false);

            modelBuilder.Entity<Aufgabe>()
                .HasOne(a => a.Kunde)
                .WithMany(k => k.Aufgaben)
                .HasForeignKey(a => a.KundeId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Aufgabe>()
                .HasIndex(a => a.IsArchived);

            modelBuilder.Entity<Kunde>()
                .HasIndex(k => k.IsArchived);

            // Tagesberichte bleiben bei Benutzerlöschung bestehen (Audit/Verlauf).
            modelBuilder.Entity<Tagesbericht>()
                .HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Einträge hängen am Bericht und werden beim Löschen des Berichts mit entfernt.
            modelBuilder.Entity<TagesberichtEintrag>()
                .HasOne(e => e.Tagesbericht)
                .WithMany(t => t.Eintraege)
                .HasForeignKey(e => e.TagesberichtId)
                .OnDelete(DeleteBehavior.Cascade);

            // Kunde ist für Tagesbericht-Einträge verpflichtend.
            modelBuilder.Entity<TagesberichtEintrag>()
                .HasOne(e => e.Kunde)
                .WithMany()
                .HasForeignKey(e => e.KundeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Aufgabe ist optional im Eintrag; bei Löschung wird nur die Referenz geleert.
            modelBuilder.Entity<TagesberichtEintrag>()
                .HasOne(e => e.Aufgabe)
                .WithMany()
                .HasForeignKey(e => e.AufgabeId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Zeiterfassung>()
                .HasOne(z => z.Aufgabe)
                .WithMany(a => a.Zeiterfassungen)
                .HasForeignKey(z => z.AufgabeId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Zeiterfassung>()
                .HasOne(z => z.Tagesbericht)
                .WithMany(t => t.Zeiterfassungen)
                .HasForeignKey(z => z.TagesberichtId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Zeiterfassung>()
                .HasOne(z => z.Benutzer)
                .WithMany()
                .HasForeignKey(z => z.BenutzerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Zeiterfassung>()
                .Property(z => z.PauseGesamtMinuten)
                .HasDefaultValue(0);

            modelBuilder.Entity<Kommentar>()
                .HasOne(k => k.Aufgabe)
                .WithMany(a => a.Kommentare)
                .HasForeignKey(k => k.AufgabeId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Kommentar>()
                .HasOne(k => k.Benutzer)
                .WithMany()
                .HasForeignKey(k => k.BenutzerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Kommentar>()
                .Property(k => k.Inhalt)
                .HasMaxLength(2000)
                .IsRequired();

            modelBuilder.Entity<Benachrichtigung>()
                .HasIndex(n => new { n.EmpfaengerBenutzerId, n.Gelesen, n.ErstelltAm });

            modelBuilder.Entity<Benachrichtigung>()
                .HasIndex(n => new { n.EmpfaengerBenutzerId, n.EreignisSchluessel });

            modelBuilder.Entity<Benachrichtigung>()
                .HasOne(n => n.EmpfaengerBenutzer)
                .WithMany()
                .HasForeignKey(n => n.EmpfaengerBenutzerId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Benachrichtigung>()
                .HasOne(n => n.Aufgabe)
                .WithMany()
                .HasForeignKey(n => n.AufgabeId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Benachrichtigung>()
                .HasOne(n => n.Kunde)
                .WithMany()
                .HasForeignKey(n => n.KundeId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Benachrichtigung>()
                .HasOne(n => n.Kommentar)
                .WithMany()
                .HasForeignKey(n => n.KommentarId)
                .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
