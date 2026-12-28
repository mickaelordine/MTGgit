namespace CommanderDeckBuilder.Core;

/// <summary>
/// Minimal oracle-card data needed for search eligibility.
/// </summary>
public sealed record CardSearchCandidate(
    string OracleId,
    string Name,
    string ColorIdentity,
    bool IsPossibleCommander,
    string NormalizedName = "",
    string TypeLine = "",
    string? OracleText = null,
    string? CommanderLegality = null,
    decimal ManaValue = 0
    )
{
    /// \brief Gives the card as a search returns it.
    public CardSearchResult ToResult() =>
        new(OracleId, Name, NormalizedName, ColorIdentity, IsPossibleCommander, TypeLine, OracleText, ManaValue);
}
