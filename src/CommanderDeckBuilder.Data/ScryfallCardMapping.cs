using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Data;

/// \brief Contains the card and printing fields read from Scryfall.
public sealed class ScryfallCardDocument
{
    public string OracleId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Layout { get; init; } = string.Empty;
    public string? ManaCost { get; init; }
    public decimal Cmc { get; init; }
    public string TypeLine { get; init; } = string.Empty;
    public string? OracleText { get; init; }
    public string? Power { get; init; }
    public string? Toughness { get; init; }
    public IReadOnlyList<string> ColorIdentity { get; init; } = [];
    public IReadOnlyList<string> ProducedMana { get; init; } = [];
    public string? CommanderLegality { get; init; }
    public string ScryfallId { get; init; } = string.Empty;
    public string SetCode { get; init; } = string.Empty;
    public string SetName { get; init; } = string.Empty;
    public string CollectorNumber { get; init; } = string.Empty;
    public string Rarity { get; init; } = string.Empty;
    public string? ReleasedAt { get; init; }
    public string? ImageUriNormal { get; init; }
    public string? ImageUriArtCrop { get; init; }
    public decimal? PriceEur { get; init; }
    public decimal? PriceUsd { get; init; }
    public IReadOnlyList<ScryfallFaceDocument> Faces { get; init; } = [];
    public IReadOnlyList<ScryfallRelatedPart> TokenParts { get; init; } = [];
}

/// \brief A token a card can make, as Scryfall relates it (`all_parts` with component "token").
/// \param ScryfallId The token printing's Scryfall id.
/// \param Name The token name.
/// \param TypeLine The token type line.
public sealed record ScryfallRelatedPart(string ScryfallId, string Name, string TypeLine);

/// \brief Contains the fields read from one Scryfall card face.
public sealed class ScryfallFaceDocument
{
    public string Name { get; init; } = string.Empty;
    public string? OracleId { get; init; }
    public string? ManaCost { get; init; }
    public string TypeLine { get; init; } = string.Empty;
    public string? OracleText { get; init; }
    public string? Power { get; init; }
    public string? Toughness { get; init; }
    public IReadOnlyList<string> ColorIdentity { get; init; } = [];
    public string? ImageUriNormal { get; init; }
    public string? ImageUriArtCrop { get; init; }
}

/// \brief Represents the normalized oracle-level card data stored locally.
public sealed record OracleCardRecord(
    string OracleId,
    string Name,
    string NormalizedName,
    string? ManaCost,
    decimal Cmc,
    string TypeLine,
    string? OracleText,
    string ColorIdentity,
    string? CommanderLegality)
{
    /// \brief Gets the mana the card can produce, in WUBRGC order ("WU", "C"; empty when it makes none).
    public string ProducedMana { get; init; } = string.Empty;
}

/// \brief Represents one released printing of an oracle card.
public sealed record CardPrintingRecord(
    string ScryfallId,
    string OracleId,
    string SetCode,
    string SetName,
    string CollectorNumber,
    string Rarity,
    string? ReleasedAt,
    string? ImageUriNormal,
    string? ImageUriArtCrop,
    string? BackImageUriNormal,
    decimal? PriceEur = null,
    decimal? PriceUsd = null);

/// \brief One object of a Scryfall snapshot to store: a deck card (MappedScryfallCard) or a token (ScryfallTokenRecord).
public abstract record ScryfallCatalogEntry;

/// \brief Couples an oracle card record with one printing record.
public sealed record MappedScryfallCard(
    OracleCardRecord OracleCard,
    CardPrintingRecord CardPrinting) : ScryfallCatalogEntry
{
    /// \brief Gets the tokens this printing can make.
    public IReadOnlyList<TokenLinkRecord> Tokens { get; init; } = [];
}

/// \brief A token an oracle card can make.
/// \param OracleId The card that makes it.
/// \param TokenScryfallId The token printing's Scryfall id.
/// \param TokenName The token name.
/// \param TokenTypeLine The token type line.
public sealed record TokenLinkRecord(string OracleId, string TokenScryfallId, string TokenName, string TokenTypeLine);

/// \brief One token printing of the snapshot (tokens are kept apart from the deck cards).
/// \param ScryfallId The token printing's Scryfall id.
/// \param Name The token name.
/// \param TypeLine The token type line.
/// \param PowerToughness Its power/toughness ("1/1"), or null for a noncreature token.
/// \param ImageUriNormal The token picture, or null.
public sealed record ScryfallTokenRecord(
    string ScryfallId,
    string Name,
    string TypeLine,
    string? PowerToughness,
    string? ImageUriNormal) : ScryfallCatalogEntry;

/// \brief Converts Scryfall source documents into normalized persistence records.
public static class ScryfallCardMapper
{
    /// \brief Scryfall layouts of token objects.
    private static readonly HashSet<string> TokenLayouts = new(StringComparer.OrdinalIgnoreCase) { "token", "double_faced_token" };

    /// \brief Scryfall layouts of objects that can never be put in a deck
    /// (tokens, emblems, art cards, Planechase/Archenemy/Vanguard cards).
    private static readonly HashSet<string> NonDeckLayouts = new(
        TokenLayouts.Concat(["emblem", "art_series", "planar", "scheme", "vanguard"]),
        StringComparer.OrdinalIgnoreCase);

    /// \brief Decides whether a Scryfall object is a card that can be put in a deck.
    /// \param source The Scryfall card document.
    /// \return False for non-deck layouts or when no oracle id exists on the card or any face; otherwise true.
    public static bool IsDeckCard(ScryfallCardDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return !NonDeckLayouts.Contains(source.Layout)
            && !string.IsNullOrEmpty(ResolveOracleId(source));
    }

    /// \brief Decides whether a printing has a market price (Magic Arena and other digital-only printings have none).
    /// \param source The Scryfall card document.
    /// \return True when the printing has a euro or a dollar price.
    public static bool IsPriced(ScryfallCardDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.PriceEur is not null || source.PriceUsd is not null;
    }

    /// \brief Decides whether a Scryfall object is a token.
    /// \param source The Scryfall card document.
    /// \return True for the token layouts.
    public static bool IsToken(ScryfallCardDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return TokenLayouts.Contains(source.Layout);
    }

    /// \brief Maps a token object (a double-faced token by its front face).
    /// \param source The token document.
    /// \return The token record.
    public static ScryfallTokenRecord MapToken(ScryfallCardDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var front = source.Faces.FirstOrDefault();
        var (power, toughness) = front is null ? (source.Power, source.Toughness) : (front.Power, front.Toughness);
        var powerToughness = power is not null && toughness is not null ? $"{power}/{toughness}" : null;
        return new ScryfallTokenRecord(
            source.ScryfallId,
            front?.Name ?? source.Name,
            front?.TypeLine ?? source.TypeLine,
            powerToughness,
            front?.ImageUriNormal ?? source.ImageUriNormal);
    }

    /// \brief Returns the card's oracle id, falling back to the first face that carries one
    /// (reversible cards carry it only on their faces).
    /// \param source The Scryfall card document.
    /// \return The oracle id, or an empty string when none exists.
    private static string ResolveOracleId(ScryfallCardDocument source)
    {
        return !HasFaceIdentity(source)
            ? source.OracleId
            : source.Faces.Select(face => face.OracleId).FirstOrDefault(id => !string.IsNullOrEmpty(id))
                ?? string.Empty;
    }

    /// \brief Tells whether the card's oracle identity lives on its faces (reversible cards
    /// have no top-level oracle id).
    /// \param source The Scryfall card document.
    /// \return True when the top-level oracle id is missing.
    private static bool HasFaceIdentity(ScryfallCardDocument source) =>
        string.IsNullOrEmpty(source.OracleId);

    /// \brief Joins the rules text of a multi-faced card's faces in face order.
    /// \param faces The card faces.
    /// \return The face texts separated by "\n//\n", or null when no face has text.
    private static string? JoinFaceOracleText(IReadOnlyList<ScryfallFaceDocument> faces)
    {
        var texts = faces
            .Select(face => face.OracleText)
            .Where(text => !string.IsNullOrEmpty(text))
            .ToArray();
        return texts.Length == 0 ? null : string.Join("\n//\n", texts);
    }

    /// \brief Maps one source card and its faces into oracle and printing records.
    /// \param source The Scryfall card document to map.
    /// \return The normalized oracle card and printing records.
    public static MappedScryfallCard Map(ScryfallCardDocument source)
    {
        var frontFace = source.Faces.FirstOrDefault();
        var backFace = source.Faces.Skip(1).FirstOrDefault();
        var oracleId = ResolveOracleId(source);
        // Both faces of a reversible card are the same card, so the face name is the card name
        // (the top-level name is "X // X").
        var name = (HasFaceIdentity(source) && frontFace is not null
            ? frontFace.Name
            : source.Name).Trim();
        var normalizedColorIdentity = string.Join(
            ',',
            source.ColorIdentity
                .Concat(source.Faces.SelectMany(face => face.ColorIdentity))
                .Where(color => !string.IsNullOrWhiteSpace(color))
                .Select(color => color.Trim().ToUpperInvariant())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(color => color, StringComparer.Ordinal));

        var oracleCard = new OracleCardRecord(
            oracleId,
            name,
            CardNameNormalizer.ToSearchKey(name),
            // A double-faced card has no top-level cost on Scryfall: it is cast by its front face.
            string.IsNullOrEmpty(source.ManaCost) ? frontFace?.ManaCost ?? source.ManaCost : source.ManaCost,
            source.Cmc,
            source.TypeLine,
            source.OracleText ?? JoinFaceOracleText(source.Faces),
            normalizedColorIdentity,
            source.CommanderLegality)
        {
            ProducedMana = string.Concat(ManaProduction.Symbols.Where(symbol =>
                source.ProducedMana.Contains(symbol.ToString(), StringComparer.OrdinalIgnoreCase))),
        };

        var printing = new CardPrintingRecord(
            source.ScryfallId,
            oracleId,
            source.SetCode,
            source.SetName,
            source.CollectorNumber,
            source.Rarity,
            source.ReleasedAt,
            frontFace?.ImageUriNormal ?? source.ImageUriNormal,
            frontFace?.ImageUriArtCrop ?? source.ImageUriArtCrop,
            backFace?.ImageUriNormal,
            source.PriceEur,
            source.PriceUsd);

        return new MappedScryfallCard(oracleCard, printing)
        {
            Tokens = source.TokenParts.Select(part => new TokenLinkRecord(oracleId, part.ScryfallId, part.Name, part.TypeLine)).ToArray(),
        };
    }
}
