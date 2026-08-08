namespace ZeitmanagementTool.Constants
{
    // Zentrale Rollen-Konstanten + Hilfslogik für Hierarchie und Priorisierung.
    public static class RoleNames
    {
        public const string Admin = "Admin";
        public const string Manager = "Manager";
        public const string Employee = "Employee";

        // Alle Rollen in der Anwendung, für Seeding.
        public static readonly string[] All = [Admin, Manager, Employee];

        // Nachgebildete Hierarchie-Logik: Admin > Manager > Employee. Gibt alle Rollen zurück, die fachlich gleich oder niedriger als die ausgewählte Rolle sind.
        // ASP.NET Core Identity selbst unterstützt keine Rollen-Hierarchie, daher muss diese Logik manuell implementiert werden, z.B. für die Zuweisung von Berechtigungen oder die Anzeige von Rollen in der UI.
        public static IReadOnlyCollection<string> ExpandHierarchy(string selectedRole)
        {
            return selectedRole switch
            {
                Admin => [Admin, Manager, Employee],
                Manager => [Manager, Employee],
                _ => [Employee]
            };
        }

        // Ermittelt die fachlich höchste Rolle.
        public static string GetPrimaryRole(IEnumerable<string> roles)
        {
            // Um die Priorität zu bestimmen, wird ein HashSet verwendet, um die Suche zu optimieren. Die Rollen werden unabhängig von der Groß-/Kleinschreibung verglichen.
            var roleSet = roles.ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (roleSet.Contains(Admin))
            {
                return Admin;
            }

            if (roleSet.Contains(Manager))
            {
                return Manager;
            }

            return Employee;
        }
    }
}
