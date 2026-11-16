using CheckLore.Core.Services;

namespace CheckLore.Tests.Infrastructure;

public sealed class TempWorkspace : IDisposable
{
    public string Root { get; }
    public WorkspaceService Workspace { get; }

    public TempWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "CheckLore.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        Workspace = new WorkspaceService(Root);
        Workspace.Ensure();
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
        catch
        {
            // best-effort cleanup
        }
    }
}
