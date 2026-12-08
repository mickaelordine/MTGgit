using System.IO;
using System.Xml.Linq;

namespace CommanderDeckBuilder.Tests;

/// \brief The app icon: the exe, the window and the taskbar show it (#25, slice 1).
public sealed class AppIconTests
{
    private const string Icon = "src/CommanderDeckBuilder.UI/Assets/app.ico";

    // Suite: icon file
    [Fact]
    public void TheIconHoldsEveryWindowsSize()
    {
        using var reader = new BinaryReader(File.OpenRead(XamlFiles.Path(Icon)));

        var reserved = reader.ReadUInt16();
        var type = reader.ReadUInt16();
        var count = reader.ReadUInt16();
        var sizes = Enumerable.Range(0, count).Select(_ =>
        {
            var entry = reader.ReadBytes(16);
            return entry[0] == 0 ? 256 : entry[0];
        }).Order();

        Assert.Equal((0, 1), ((int)reserved, (int)type));
        Assert.Equal([16, 24, 32, 48, 64, 128, 256], sizes);
    }

    [Fact]
    public void TheIconCanBeRegeneratedFromItsScript()
    {
        Assert.True(File.Exists(XamlFiles.Path("tools/icon/make-icon.ps1")));
    }

    // Suite: project and window wiring
    [Fact]
    public void TheExeAndTheWindowUseTheIcon()
    {
        var project = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/CommanderDeckBuilder.UI.csproj"));
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));

        Assert.Equal(@"Assets\app.ico", project.Descendants("ApplicationIcon").Single().Value);
        Assert.Contains(project.Descendants("Resource"), resource => (string?)resource.Attribute("Include") == @"Assets\app.ico");
        Assert.Equal("Assets/app.ico", (string?)window.Root!.Attribute("Icon"));
    }
}
