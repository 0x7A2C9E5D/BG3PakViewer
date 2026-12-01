using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using BG3PakViewer.Contracts.RecentFiles;
using BG3PakViewer.Services.JsonConverters;
using BG3PakViewer.Models;
using BG3PakViewer.Shared.Applications;
using Serilog;

namespace BG3PakViewer.Services;

/// <summary>
///     Settings persistence service
/// </summary>
internal interface ISettingsPersistenceService
{
    /// <summary>
    ///     Save settings
    /// </summary>
    /// <param name="settings"></param>
    /// <typeparam name="T"></typeparam>
    void Save<T>(T settings);

    /// <summary>
    ///     Load settings
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    T Load<T>() where T : new();
}

/// <summary>
///     Settings persistence service
/// </summary>
internal class SettingsPersistenceService : ISettingsPersistenceService
{
    private readonly string _filePath;

    /// <summary>
    ///     JSON serializer options
    /// </summary>
    private readonly JsonSerializerOptions _jsonSerializerOptions = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(),
            new InterfaceJsonConverter<IRecentFileEntry, RecentFileEntry>(),
            new ObservableCollectionJsonConverter<IRecentFileEntry>()
        }
    };

    /// <summary>
    ///     Settings persistence service
    /// </summary>
    public SettingsPersistenceService() : this(AppPaths.ConfigPath)
    {
    }

    /// <summary>
    ///     Settings persistence service
    /// </summary>
    /// <param name="filePath"></param>
    public SettingsPersistenceService(string filePath)
    {
        _filePath = filePath;
        try
        {
            var configDirectory = Directory.GetParent(filePath)!.FullName;
            Directory.CreateDirectory(configDirectory);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to create the configuration directory for: {FilePath}", filePath);
        }
    }

    /// <summary>
    ///     Save settings
    /// </summary>
    /// <param name="settings"></param>
    /// <typeparam name="T"></typeparam>
    public void Save<T>(T settings)
    {
        try
        {
            var tempPath = _filePath + ".tmp";
            using (var stream = File.Create(tempPath))
            {
                JsonSerializer.Serialize(stream, settings, _jsonSerializerOptions);
            }

            File.Move(tempPath, _filePath, true);
            Log.Debug("Settings saved to {FilePath}", _filePath);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to save settings to {FilePath}", _filePath);
        }
    }

    /// <summary>
    ///     Load settings
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    public T Load<T>() where T : new()
    {
        if (!File.Exists(_filePath))
        {
            Log.Debug("No settings file at {FilePath}; using defaults", _filePath);
            return new T();
        }

        try
        {
            var content = File.ReadAllText(_filePath);
            var result = JsonSerializer.Deserialize<T>(content, _jsonSerializerOptions);
            if (result is null)
            {
                Log.Warning("Settings file {FilePath} held no usable content; using defaults", _filePath);
                return new T();
            }

            Log.Debug("Settings loaded from {FilePath}", _filePath);
            return result;
        }
        catch (Exception ex)
        {
            // A corrupted or unreadable settings file must not keep the application from starting.
            Log.Error(ex, "Failed to load settings from {FilePath}; using defaults", _filePath);
            return new T();
        }
    }
}
