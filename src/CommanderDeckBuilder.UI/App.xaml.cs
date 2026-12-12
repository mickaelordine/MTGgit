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

        // Fire and forget: StartAsync never throws and reports its state in the footer.
        _ = serviceProvider.GetRequiredService<CatalogSyncViewModel>().StartAsync();

        // Fire and forget: CheckAsync never throws; a newer release shows a banner.
        _ = serviceProvider.GetRequiredService<AppUpdateViewModel>().CheckAsync();

        // Fire and forget: CheckAsync never throws; after an update a banner lists what's new.
        _ = serviceProvider.GetRequiredService<WhatsNewViewModel>().CheckAsync();
    }
}

