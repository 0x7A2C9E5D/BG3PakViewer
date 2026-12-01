using System.Collections.ObjectModel;
using BG3PakViewer.Contracts.RecentFiles;

namespace BG3PakViewer.Contracts.Settings;

/// <summary>
///     App settings
/// </summary>
public interface IAppSettings
{
    /// <summary>
    ///     Gets the collection of recently opened items
    /// </summary>
    public ObservableCollection<IRecentFileEntry> RecentItems { get; }

    /// <summary>
    ///     Gets or sets the application language
    /// </summary>
    public string Language { get; set; }

    /// <summary>
    ///     Gets the URL to the NexusMods page for this application
    /// </summary>
    public string NexusModsUrl { get; }

    /// <summary>
    ///     Max preview lines
    /// </summary>
    public int MaxPreviewLines { get; set; }

    /// <summary>
    ///     Default open directory
    /// </summary>
    public string DefaultOpenDirectory { get; set; }

    /// <summary>
    ///     Default export directory
    /// </summary>
    public string DefaultExportDirectory { get; set; }
}
