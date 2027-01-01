using System.IO.Compression;

namespace CommanderDeckBuilder.Data;

/// \brief The data the ScryLens engine works on, unpacked. The three files belong together (same card numbers).
/// \param Cards The card pack (texts, tags, prices, ranks).
/// \param Model The recommendation model (Commander Synergy-192).
/// \param Combos The combos of Commander Spellbook.
public sealed record ScryLensData(byte[] Cards, byte[] Model, byte[] Combos);

/// \brief The ScryLens files shipped inside the app (see README.md): nothing is ever downloaded.
public static class ScryLensAssets
{
    /// \brief Unpacks the data.
    public static ScryLensData Read() => new(Unzip("cards.bin.gz"), Unzip("model.bin.gz"), Unzip("combos.bin.gz"));

    /// \brief Opens a shipped file.
    /// \param name The file name.
    internal static Stream Open(string name) =>
        typeof(ScryLensAssets).Assembly.GetManifestResourceStream("CommanderDeckBuilder.Data.ScryLens." + name)
        ?? throw new InvalidOperationException($"The app was built without the ScryLens file {name}.");

    private static byte[] Unzip(string name)
    {
        using var gzip = new GZipStream(Open(name), CompressionMode.Decompress);
        using var body = new MemoryStream();
        gzip.CopyTo(body);
        return body.ToArray();
    }
}
