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
        serviceProvider.GetRequiredService<SqliteDatabaseInitializer>().Initialize();
        var mainWindow = serviceProvider.GetRequiredService<MainWindow>();
        MainWindow = mainWindow;
        mainWindow.Show();
        serviceProvider.GetRequiredService<ShellViewModel>().Start();

        // Fire and forget: StartAsync never throws and reports its state in the footer.
        _ = serviceProvider.GetRequiredService<CatalogSyncViewModel>().StartAsync();
    }
}

