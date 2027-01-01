using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief ScryLens's engine and data ship inside the app: its site is never contacted (ScryLens, slice 6).
public sealed class ScryLensAssetsTests
{
    private static readonly string Root = Path.GetDirectoryName(XamlFiles.Path("justfile"))!;

    [Fact]
    public void TheShippedFilesAreTheOnesTheirManifestNames()
    {
        var manifest = JsonDocument.Parse(Resource("manifest.json")).RootElement;
        var model = manifest.GetProperty("models").GetProperty("synergy");
        var combos = manifest.GetProperty("combos");

        Assert.Equal(manifest.GetProperty("wasm_file").GetString(), $"scrylens-{HashOf("scrylens.wasm")[..10]}.wasm");
        Assert.Equal(manifest.GetProperty("pack_sha256_12").GetString(), HashOf("cards.bin.gz")[..12]);
        Assert.Equal(model.GetProperty("sha256_12").GetString(), HashOf("model.bin.gz")[..12]);
        Assert.Equal(combos.GetProperty("sha256_12").GetString(), HashOf("combos.bin.gz")[..12]);
    }

    [Fact]
    public void TheDataIsUnpackedWithoutNetworkNorFiles()
    {
        var manifest = JsonDocument.Parse(Resource("manifest.json")).RootElement;

        var data = ScryLensAssets.Read();

        Assert.Equal(manifest.GetProperty("pack_raw_bytes").GetInt32(), data.Cards.Length);
        Assert.Equal(manifest.GetProperty("models").GetProperty("synergy").GetProperty("raw_bytes").GetInt32(), data.Model.Length);
        Assert.Equal(manifest.GetProperty("combos").GetProperty("raw_bytes").GetInt32(), data.Combos.Length);
    }

    [Fact]
    public void TheLicenseShipsWithThem() => Assert.Contains("Alessandro Grassi", new StreamReader(new MemoryStream(Resource("LICENSE.txt"))).ReadToEnd());

    [Fact]
    public void NoCodeOfTheAppNamesTheScryLensSite()
    {
        var sources = Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".xaml" && !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

        Assert.DoesNotContain(sources, file => File.ReadAllText(file).Contains("agras.si", StringComparison.OrdinalIgnoreCase));
    }

    private static string HashOf(string name) => Convert.ToHexString(SHA256.HashData(Resource(name))).ToLowerInvariant();

    private static byte[] Resource(string name)
    {
        using var stream = typeof(ScryLensAssets).Assembly.GetManifestResourceStream("CommanderDeckBuilder.Data.ScryLens." + name)!;
        using var body = new MemoryStream();
        stream.CopyTo(body);
        return body.ToArray();
    }
}
