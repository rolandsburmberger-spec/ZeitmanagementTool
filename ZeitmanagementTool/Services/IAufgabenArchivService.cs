namespace ZeitmanagementTool.Services
{
    public interface IAufgabenArchivService
    {
        Task<bool> ArchiveTaskAsync(int aufgabeId, CancellationToken cancellationToken = default);
        Task<bool> RestoreTaskAsync(int aufgabeId, CancellationToken cancellationToken = default);
    }
}
