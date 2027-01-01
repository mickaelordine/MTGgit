using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CommanderDeckBuilder.Core;
using Wasmtime;

namespace CommanderDeckBuilder.Data;

/// \brief The engine refused its data or a question.
public sealed class ScryLensException(string message) : Exception(message);

/// \brief The ScryLens engine with its data loaded. Not thread-safe.
public interface IScryLensEngine : IDisposable
{
    /// \brief Finds cards for a deck.
    IReadOnlyList<ScryLensHit> Discover(ScryLensQuery query);

    /// \brief Finds the tags whose name or description contains a text, the most used first.
    IReadOnlyList<ScryLensTag> Tags(string text);

    /// \brief Reports on a deck: bracket, roles, gaps.
    /// \param deck The deck ("Commander", "Deck" sections).
    ScryLensReport Analyze(string deck);

    /// \brief Finds the combos of a deck, and those one card away within its colors.
    /// \param deck The deck ("Commander", "Deck" sections).
    ScryLensCombos FindCombos(string deck);
}

/// \brief Runs the shipped ScryLens module (ScryLens/README.md) in Wasmtime.
/// \details The module takes and gives bytes in its own memory: alloc a buffer, fill it, call, read out_ptr/out_len.
public sealed class WasmScryLensEngine : IScryLensEngine
{
    /// \brief The engine needs about 75 MB; damaged data must not take all the memory of the computer.
    private const long MaximumMemory = 512L * 1024 * 1024;

    private readonly Engine _engine = new();
    private readonly Store _store;
    private readonly Instance _instance;
    private readonly Memory _memory;
    private string[]? _oracleTexts;

    /// \brief Starts the engine and loads its data; it takes a couple of seconds.
    /// \param data The cards, the model and the combos.
    /// \exception ScryLensException The engine cannot read the data.
    public WasmScryLensEngine(ScryLensData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        _store = new Store(_engine);
        try
        {
            _store.SetLimits(memorySize: MaximumMemory);
            using var stream = ScryLensAssets.Open("scrylens.wasm");
            using var module = Module.FromStream(_engine, "scrylens", stream);
            using var linker = new Linker(_engine);
            _instance = linker.Instantiate(_store, module);
            _memory = _instance.GetMemory("memory") ?? throw new ScryLensException("The ScryLens engine has no memory.");
            Call("load_pack", data.Cards);
            Read(Function<Func<int>>("build_index", _instance.GetFunction<int>)());
            // The buffers of the model and of the combos then belong to the engine.
            var status = Call("load_synergy_owned", data.Model, freeInput: false);
            UsesModel = JsonDocument.Parse(status).RootElement.GetProperty("synergy").GetBoolean();
            Call("load_combos_owned", data.Combos, freeInput: false);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// \brief Gets whether the recommendation model is loaded.
    public bool UsesModel { get; }

    /// <inheritdoc />
    public IReadOnlyList<ScryLensHit> Discover(ScryLensQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.OraclePatterns.Count > 0)
        {
            Call("set_mask", CardsMatching(query.OraclePatterns));
        }

        return Ask<Response>(query.IsRanked ? "discover" : "find", query).Top;
    }

    /// <inheritdoc />
    public IReadOnlyList<ScryLensTag> Tags(string text) =>
        Ask<Tag[]>("tags", new { query = text, limit = 0 }).Select(tag => new ScryLensTag(tag.Slug, tag.Cards, tag.Description)).ToArray();

    /// <inheritdoc />
    public ScryLensReport Analyze(string deck) => Ask<ScryLensReport>("gaps", new { deck });

    /// <inheritdoc />
    /// \details The engine stops at the limit in its own order: all are asked, to find the most played.
    public ScryLensCombos FindCombos(string deck) => Ask<ScryLensCombos>("check_combos", new { deck, limit = int.MaxValue });

    /// <inheritdoc />
    public void Dispose()
    {
        _store.Dispose();
        _engine.Dispose();
    }

    private static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// \brief The engine has no regular expressions: it is given the cards whose rules text matches, a bit for each.
    private byte[] CardsMatching(IReadOnlyList<string> patterns)
    {
        Regex[] expressions;
        try
        {
            // Without backtracking no pattern can take forever.
            expressions = patterns.Select(pattern => new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)).ToArray();
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            throw new ScryLensException($"The rules text pattern cannot be used: {exception.Message}");
        }

        _oracleTexts ??= Encoding.UTF8.GetString(Read(Function<Func<int>>("get_oracles", _instance.GetFunction<int>)())).Split('\u001e');
        var mask = new byte[(_oracleTexts.Length + 7) / 8];
        for (var card = 0; card < _oracleTexts.Length; card++)
        {
            if (expressions.All(expression => expression.IsMatch(_oracleTexts[card])))
            {
                mask[card >> 3] |= (byte)(1 << (card & 7));
            }
        }

        return mask;
    }

    private T Ask<T>(string function, object question) => JsonSerializer.Deserialize<T>(Call(function, JsonSerializer.SerializeToUtf8Bytes(question, Options)))!;

    private byte[] Call(string function, byte[] input, bool freeInput = true)
    {
        var pointer = Function<Func<int, int>>("alloc", _instance.GetFunction<int, int>)(input.Length);
        input.CopyTo(_memory.GetSpan((uint)pointer, input.Length));
        var result = Function<Func<int, int, int>>(function, _instance.GetFunction<int, int, int>)(pointer, input.Length);
        if (freeInput)
        {
            (_instance.GetAction<int, int>("dealloc") ?? throw Missing("dealloc"))(pointer, input.Length);
        }

        return Read(result);
    }

    /// \brief Reads the answer of the last call; a result other than 0 is an error.
    private byte[] Read(int result)
    {
        var pointer = Function<Func<int>>("out_ptr", _instance.GetFunction<int>)();
        var length = Function<Func<int>>("out_len", _instance.GetFunction<int>)();
        var answer = _memory.GetSpan((uint)pointer, length).ToArray();
        return result == 0 ? answer : throw new ScryLensException(JsonDocument.Parse(answer).RootElement.GetProperty("error").GetString()!);
    }

    private static T Function<T>(string name, Func<string, T?> find) where T : Delegate => find(name) ?? throw Missing(name);

    private static ScryLensException Missing(string name) => new($"The ScryLens engine has no function {name}.");

    private sealed record Tag(
        [property: JsonPropertyName("slug")] string Slug,
        [property: JsonPropertyName("cards")] int Cards,
        [property: JsonPropertyName("description")] string Description);

    private sealed record Response([property: JsonPropertyName("top")] IReadOnlyList<ScryLensHit> Top);
}
