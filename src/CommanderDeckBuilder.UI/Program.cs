using Velopack;

namespace CommanderDeckBuilder.UI;

/// \brief The entry point: Velopack first (it handles install, update and uninstall hooks, and may exit right away),
/// then the WPF application.
public static class Program
{
    /// \brief Starts the app.
    /// \param args The command line.
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().Run();
        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
