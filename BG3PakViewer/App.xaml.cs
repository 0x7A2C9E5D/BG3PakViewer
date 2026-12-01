using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Reactive;
using System.Reflection;
using System.Windows;
using BG3PakViewer.Contracts.Clipboard;
using BG3PakViewer.Contracts.Logging;
using BG3PakViewer.Contracts.Packages;
using BG3PakViewer.Contracts.Preview;
using BG3PakViewer.Contracts.RecentFiles;
using BG3PakViewer.Contracts.Settings;
using BG3PakViewer.Contracts.ShellIntegration;
using BG3PakViewer.Dialogs.ViewModels;
using BG3PakViewer.Dialogs.Views;
using BG3PakViewer.Locales;
using BG3PakViewer.Models;
using BG3PakViewer.Services;
using BG3PakViewer.Services.ExportStrategies;
using BG3PakViewer.Services.PreviewHandlers;
using BG3PakViewer.Shared.Applications;
using BG3PakViewer.ViewModels;
using BG3PakViewer.Views;
using BG3PakViewer.VirtualTextures.Catalog;
using BG3PakViewer.VirtualTextures.Extraction;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Messaging;
using HanumanInstitute.MvvmDialogs;
using HanumanInstitute.MvvmDialogs.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;
using Syncfusion.Licensing;
using MessageBox = iNKORE.UI.WPF.Modern.Controls.MessageBox;

namespace BG3PakViewer;

/// <summary>
///     Interaction logic for App.xaml
/// </summary>
public sealed partial class App : IAsyncDisposable
{
    private bool _disposedValue;
    private bool _initialized;
    private ObserverBase<LogEvent>? _logObserver;
    private ServiceProvider? _services;

    /// <summary>
    ///     Saves the settings, then releases the container and the log observer.
    /// </summary>
    /// <remarks>
    ///     The container owns async-only singletons (the virtual texture extractor, the package service
    ///     and the main window view model), so it has to be released asynchronously. It is awaited from
    ///     <see cref="OnMainWindowClosed" /> before the application shuts down.
    /// </remarks>
    /// <returns>A task that completes when the settings are saved and the resources are released.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_disposedValue) return;
        SaveSettings();
        await DisposeServicesAsync();
        DisposeLogObserver();
        _disposedValue = true;
    }

    /// <summary>
    ///     Saves the settings the application loaded.
    /// </summary>
    private void SaveSettings()
    {
        if (_initialized)
            Ioc.Default.GetRequiredService<ISettingsPersistenceService>()
                .Save(Ioc.Default.GetRequiredService<IAppSettings>());
    }

    /// <summary>
    ///     Releases the service container, which owns the async-only singletons.
    /// </summary>
    private async ValueTask DisposeServicesAsync()
    {
        if (_services is null) return;
        await _services.DisposeAsync();
    }

    /// <summary>
    ///     Releases the observer that feeds the in-app log view.
    /// </summary>
    private void DisposeLogObserver()
    {
        _logObserver?.Dispose();
    }

    /// <summary>
    ///     Configure services
    /// </summary>
    private void ConfigureServices()
    {
        _services = new ServiceCollection()
            .AddSingleton<ICultureResolver, CultureResolver>()
            .AddSingleton<ILogAccessService, LogAccessService>()
            .AddSingleton<ISettingsPersistenceService, SettingsPersistenceService>()
            .AddSingleton<IAppSettings, AppSettings>(x => x
                .GetRequiredService<ISettingsPersistenceService>().Load<AppSettings>())
            .AddSingleton<IShellOpenService, ShellOpenService>()
            .AddSingleton<IClipboardService, ClipboardService>()
            .AddSingleton<ISettingsManagerService, SettingsManagerService>()
            .AddSingleton<IPackageService, PackageService>()
            .AddSingleton<IRecentFilesService>(x => new RecentFilesService(
                x.GetRequiredService<IAppSettings>().RecentItems))
            .AddSingleton<IAppDiagnosticsService, AppDiagnosticsService>()
            .AddSingleton<IViewLocator, StrongViewLocator>(_ => CreateViewLocator())
            .AddSingleton<IDialogManager, DialogManager>()
            .AddSingleton<IDialogService, DialogService>()
            .AddSingleton<ICheckUpdateService, CheckUpdateService>()
            .AddLogging(b => b.AddSerilog())
            .AddSingleton<IExportStrategy, ImageExportStrategy>()
            .AddSingleton<IExportStrategy, Model3DExportStrategy>()
            .AddSingleton<IExportStrategy, AudioExportStrategy>()
            .AddSingleton<IExportStrategy, LocalizationExportStrategy>()
            .AddSingleton<IExportStrategy, LarianResourceExportStrategy>()
            .AddSingleton<IExportStrategy, VirtualTextureExportStrategy>()
            .AddSingleton<IPreviewHandler, PlainTextPreviewHandler>()
            .AddSingleton<IPreviewHandler, LarianResourcePreviewHandler>()
            .AddSingleton<IPreviewHandler, LocalizationPreviewHandler>()
            .AddSingleton<IPreviewHandler, ImagePreviewHandler>()
            .AddSingleton<IPreviewHandler, Model3DPreviewHandler>()
            .AddSingleton<IPreviewHandler, StoryScriptsPreviewHandler>()
            .AddSingleton<IPreviewHandler, VirtualTexturePreviewHandler>()
            .AddSingleton<IPreviewService, PreviewService>()
            .AddSingleton<IExportService, ExportService>()
            .AddSingleton<IPreviewExportService, PreviewExportService>()
            .AddSingleton<IVirtualTextureCatalog, VirtualTextureCatalog>()
            .AddSingleton<IVirtualTextureExtractor, VirtualTextureExtractor>()
            .AddSingleton<IMessenger, WeakReferenceMessenger>()
            .AddSingleton<MainWindowViewModel>()
            .BuildServiceProvider();
        Ioc.Default.ConfigureServices(_services);
    }

    /// <summary>
    ///     Create view locator
    /// </summary>
    /// <returns></returns>
    private static StrongViewLocator CreateViewLocator()
    {
        var viewLocator = new StrongViewLocator();
        viewLocator.Register<LogDialogViewModel, LogDialog>();
        viewLocator.Register<AboutDialogViewModel, AboutDialog>();
        viewLocator.Register<RecentDialogViewModel, RecentDialog>();
        viewLocator.Register<SettingsDialogViewModel, SettingsDialog>();
        viewLocator.Register<VirtualTextureDialogViewModel, VirtualTextureDialog>();
        return viewLocator;
    }

    /// <summary>
    ///     Initialize main window
    /// </summary>
    private void InitializeMainWindow()
    {
        var mainWindow = new MainWindow
        {
            DataContext = Ioc.Default.GetRequiredService<MainWindowViewModel>()
        };
        // The window closes before the application does, so this is the one place the release can be
        // awaited: OnExit is synchronous, and waiting there for work that needs the UI thread would
        // deadlock. The application waits here and shuts down once everything is released.
        mainWindow.Closed += OnMainWindowClosed;
        mainWindow.Show();
    }

    /// <summary>
    ///     Releases the application once the main window has closed, then shuts the application down.
    /// </summary>
    /// <param name="sender">The closed window.</param>
    /// <param name="e">The event data.</param>
    // ReSharper disable once AsyncVoidEventHandlerMethod
    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        try
        {
            await DisposeAsync();
        }
        finally
        {
            Shutdown();
        }
    }

    /// <summary>
    ///     Initialize application
    /// </summary>
    private void InitializeApplication()
    {
        InitializeLogging();
        SetupExceptionHandling();
        InitializeCulture();
        RegisterSyncfusionLicense();
        InitializeSettingsManager();
        LogStartupInformation();
        InitializeMainWindow();
        // Set last: a failure before this point leaves the instance uninitialized, so the release must
        // not save the settings it never loaded.
        _initialized = true;
    }

    /// <summary>
    ///     Log startup information
    /// </summary>
    private static void LogStartupInformation()
    {
        Ioc.Default.GetRequiredService<IAppDiagnosticsService>().LogStartupInfo();
    }

    /// <summary>
    ///     Initialize settings manager
    /// </summary>
    private static void InitializeSettingsManager()
    {
        _ = Ioc.Default.GetRequiredService<ISettingsManagerService>();
    }

    /// <summary>
    ///     Initialize logging
    /// </summary>
    private void InitializeLogging()
    {
        // The early logger writes to the same file, and a file sink keeps its log file open for
        // itself: the sink of the pipeline below cannot open it and silently writes nothing, so
        // everything logged while the application runs would be lost. Closing the early logger
        // first flushes what it captured and hands the file over.
        Log.CloseAndFlush();

        _logObserver = new AnonymousObserver<LogEvent>(Ioc.Default.GetRequiredService<ILogAccessService>().Add);

        Log.Logger = new LoggerConfiguration()
            .WriteTo.File(
                Path.Combine(AppPaths.LogDirectory, "log.txt"),
                rollingInterval: RollingInterval.Day,
                formatProvider: CultureInfo.InvariantCulture)
            .WriteTo.Observers(x => x.Subscribe(_logObserver))
            .CreateLogger();
    }

    /// <summary>
    ///     Initialize culture
    /// </summary>
    private static void InitializeCulture()
    {
        var appSettings = Ioc.Default.GetRequiredService<IAppSettings>();
        // A settings file can hold no language at all or one this build does not know (hand edit, or a
        // culture that disappeared with an OS update). Resolving it blindly used to throw here, which is
        // the startup path: the process then ended up without a window. Fall back to a supported culture
        // and store the effective name back when it differs, so the same broken value is not resolved again.
        var cultureInfo = ResolveConfiguredCulture(appSettings.Language) ??
                          Ioc.Default.GetRequiredService<ICultureResolver>().ResolveCurrentCulture();
        if (appSettings.Language != cultureInfo.Name)
            appSettings.Language = cultureInfo.Name;
        I18NExtension.Culture = cultureInfo;
    }

    /// <summary>
    ///     Resolves the culture for the language name stored in the settings
    /// </summary>
    /// <param name="language">The language name stored in the settings</param>
    /// <returns>The culture, or <c>null</c> when the name is empty, null or unknown</returns>
    private static CultureInfo? ResolveConfiguredCulture(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return null;

        try
        {
            return CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException ex)
        {
            Log.Warning(ex, "Configured language {Language} is unknown; falling back", language);
            return null;
        }
    }

    /// <summary>
    ///     Register syncfusion license
    /// </summary>
    private static void RegisterSyncfusionLicense()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("BG3PakViewer.Syncfusion.lic")!;
        using var reader = new StreamReader(stream);
        SyncfusionLicenseProvider.RegisterLicense(reader.ReadToEnd());
    }

    /// <summary>
    ///     Setup exception handling
    /// </summary>
    private void SetupExceptionHandling()
    {
        DispatcherUnhandledException += static (_, e) =>
        {
            e.Handled = true;
            var ex = e.Exception;
            Log.Error(ex, "Unhandled exception: {ExceptionMessage}", ex.Message);
        };

        TaskScheduler.UnobservedTaskException += static (_, e) =>
        {
            var ex = e.Exception;
            Log.Error(ex, "Unobserved task exception: {ExceptionMessage}", ex.Message);
        };
    }

    /// <summary>
    ///     Initializes the application.
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        // Set up logging before anything else: the full pipeline also feeds the in-app log view and
        // depends on the service container, so failures before that point would otherwise be lost.
        InitializeEarlyLogging();

        // Registering constructs no other singleton and loads no settings: those factories are lazy.
        // Keep the startup-failure report this call had inside StartApplication's guard.
        try
        {
            ConfigureServices();
        }
        catch (Exception ex)
        {
            ReportStartupFailure(ex);
            return;
        }

        // The main window releases the application after it has closed, because stopping the virtual
        // texture index is asynchronous: the application waits for that instead of ending with the
        // last window (see OnMainWindowClosed).
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        StartApplication();
    }

    /// <summary>
    ///     Initializes the application, reporting a failure to the user instead of leaving a running
    ///     process without a window.
    /// </summary>
    private void StartApplication()
    {
        // The dispatcher exception handler installed by InitializeApplication swallows anything thrown
        // from it, so a startup failure has to be caught here: otherwise WPF keeps running the message
        // loop while InitializeMainWindow never ran, and the user is left with a windowless process.
        try
        {
            InitializeApplication();
        }
        catch (Exception ex)
        {
            ReportStartupFailure(ex);
        }
    }

    /// <summary>
    ///     Reports a startup failure and shuts the application down with a failing exit code.
    /// </summary>
    /// <param name="exception">The exception that stopped the startup.</param>
    // CA1863 suggests caching the format template as a CompositeFormat, but the template is
    // localized and the UI culture can change at runtime: a cache would pin it to one language.
    // This is a cold path (startup failure only), so the repeated parse cost is irrelevant.
    [SuppressMessage("Performance", "CA1863:Use 'CompositeFormat'",
        Justification = "The format template is localized; caching would pin it to one language.")]
    private void ReportStartupFailure(Exception exception)
    {
        Log.Error(exception, "Application failed to start");
        // The message box is the only window on this path: with the default OnLastWindowClose, closing
        // it would start a shutdown with exit code 0, and the Shutdown(1) below would then hit the
        // "already shutting down" early return in CriticalShutdown and lose the exit code. Pin the mode
        // so this method owns the shutdown and the failing code is the one that reaches the process.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        MessageBox.Show(
            string.Format(CultureInfo.CurrentCulture, Strings.StartupFailedMessage, exception.Message),
            Strings.StartupFailedCaption, MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    /// <summary>
    ///     Initialize early logging
    /// </summary>
    private static void InitializeEarlyLogging()
    {
        Log.Logger = new LoggerConfiguration()
            .WriteTo.File(
                Path.Combine(AppPaths.LogDirectory, "log.txt"),
                rollingInterval: RollingInterval.Day,
                formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();
    }

    /// <summary>
    ///     Flushes the log; the application itself is released by <see cref="OnMainWindowClosed" />
    ///     before the shutdown.
    /// </summary>
    protected override void OnExit(ExitEventArgs e)
    {
        // The file sink keeps its handle open until it is closed: flush it here so nothing is lost
        // and the file is released before the process ends.
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
