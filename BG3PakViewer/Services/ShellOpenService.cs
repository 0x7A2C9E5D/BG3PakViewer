using System.Diagnostics;
using BG3PakViewer.Contracts.ShellIntegration;
using Serilog;

namespace BG3PakViewer.Services;

/// <summary>
///     Shell open service
/// </summary>
internal class ShellOpenService : IShellOpenService
{
    /// <summary>
    ///     Open
    /// </summary>
    /// <param name="path"></param>
    public void Open(string path)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
            Log.Information("Opened external resource: {Path}", path);
        }
        catch (Exception ex)
        {
            // No handler is registered for the target or the path is gone; the click just does
            // nothing in the UI, so the log is the only trace left behind.
            Log.Error(ex, "Failed to open external resource: {Path}", path);
        }
    }
}
