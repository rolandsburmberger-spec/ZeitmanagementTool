namespace ZeitmanagementTool.Configuration
{
    public class IdentitySeedOptions
    {
        public const string SectionName = "IdentitySeed";

        public string AdminEmail { get; set; } = "admin@zeitmanagement.local";
        public string AdminPassword { get; set; } = "Admin123!";
        public string AdminVorname { get; set; } = "System";
        public string AdminNachname { get; set; } = "Admin";
    }
}
