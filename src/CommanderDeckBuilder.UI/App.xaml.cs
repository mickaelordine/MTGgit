using System.Windows;
using CommanderDeckBuilder.Data;
using Microsoft.Extensions.DependencyInjection;

namespace CommanderDeckBuilder.UI;

/// \brief Defines the WPF application startup composition.
public partial class App : Application
{
    /// \brief Initializes services, creates the database, displays the main window and starts the background catalog sync.
    /// \param e The WPF startup event arguments.
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var serviceProvider = AppHost.CreateServiceProvider();
        try
        {
            serviceProvider.GetRequiredService<SqliteDatabaseInitializer>().Initialize();
        }
        catch (NewerDatabaseSchemaException exception)
        {
            // A database written by a newer version is never touched: the user updates the app instead.
            MessageBox.Show(exception.Message, "MTGgit", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }
        var mainWindow = serviceProvider.GetRequiredService<MainWindow>();
        MainWindow = mainWindow;
        mainWindow.Show();
        serviceProvider.GetRequiredService<ShellViewModel>().Start();

        // Fire and forget: neither throws. The backup goes first, as the sync keeps the database busy; a failed one is
        // shown on the Home, the state of the sync in the footer.
        _ = BackUpThenSyncAsync(serviceProvider);

        // Fire and forget: CheckAsync never throws; a newer release shows a banner.
        _ = serviceProvider.GetRequiredService<AppUpdateViewModel>().CheckAsync();

        // Fire and forget: CheckAsync never throws; after an update a banner lists what's new.
        _ = serviceProvider.GetRequiredService<WhatsNewViewModel>().CheckAsync();
    }

    private static async Task BackUpThenSyncAsync(IServiceProvider services)
    {
        await services.GetRequiredService<LibraryBackupViewModel>().RunAutomaticAsync();
        await services.GetRequiredService<CatalogSyncViewModel>().StartAsync();
    }
}

