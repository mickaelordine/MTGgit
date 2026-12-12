using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The global tags (#!) of the library are offered in every deck (round 7, R4).
public sealed class GlobalTagsTests
{
    [Fact]
    public void TheGlobalTagsComeFromEveryDeckAndEveryRecordedUse()
    {
        var usages = new[] { new TagUsage("#!Ramp", Guid.NewGuid(), DateTimeOffset.UnixEpoch), new TagUsage("#steal", Guid.NewGuid(), DateTimeOffset.UnixEpoch) };

        var tags = GlobalTags.From(usages, ["#!mill", "#goblins", "#!ramp", "#!counter"]);

        Assert.Equal(["#!counter", "#!mill", "#!ramp"], tags);
    }

    [Fact]
    public void KnownGlobalTagsAreSuggestedWhileTyping()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));

        var suggestions = new TagSuggestionService().GetSuggestions(deck, [deck], "#!mi", knownGlobalTags: ["#!mill", "#!mindcontrol", "#mischief"]);

        Assert.Equal(["#!mill", "#!mindcontrol"], suggestions);
    }

    [Fact]
    public void AHiddenGlobalTagIsNotOffered()
    {
        var usages = new[] { new TagUsage("#!ramp", Guid.NewGuid(), DateTimeOffset.UnixEpoch) };

        var tags = GlobalTags.From(usages, ["#!mill", "#!typo"], hidden: ["#!typo", "#!ramp"]);

        Assert.Equal(["#!mill"], tags);
    }
}
