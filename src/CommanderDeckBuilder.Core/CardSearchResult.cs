namespace CommanderDeckBuilder.Core;

/// <summary>
/// Oracle-level data returned by card search.
/// </summary>
/// <param name="TypeLine">The Oracle type line (empty when the source does not provide it).</param>
/// <param name="OracleText">The Oracle rules text, used to detect Commander pairing abilities.</param>
/// <param name="ManaValue">The mana value (0 when the source does not provide it).</param>
public sealed record CardSearchResult(
    string OracleId,
    string Name,
    string NormalizedName,
    string ColorIdentity,
    bool IsPossibleCommander,
    string TypeLine = "",
    string? OracleText = null,
    decimal ManaValue = 0
    );
