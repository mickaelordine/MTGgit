using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The effects recognized in a card's rules text (similar cards, slice 1).
public sealed class CardEffectsTests
{
    [Theory]
    [InlineData("Draw two cards.", "Draw")]
    [InlineData("Destroy target creature.", "Destroy")]
    [InlineData("Destroy up to one target artifact or enchantment.", "Destroy")]
    [InlineData("Destroy all creatures. They can't be regenerated.", "Destroy", "Board wipe")]
    [InlineData("Exile target creature.", "Exile")]
    [InlineData("Return target nonland permanent to its owner's hand.", "Bounce")]
    [InlineData("Counter target spell.", "Counterspell")]
    [InlineData("Put a +1/+1 counter on target creature.", "+1/+1 counters")]
    [InlineData("Permanents you control gain hexproof and indestructible until end of turn.", "Hexproof", "Indestructible")]
    [InlineData("Search your library for a basic land card, put it onto the battlefield tapped, then shuffle.", "Land ramp")]
    [InlineData("Search your library for a card, put that card into your hand, then shuffle.", "Tutor")]
    [InlineData("{T}: Add {C}{C}.", "Mana")]
    [InlineData("Return target creature card from your graveyard to the battlefield.", "Reanimate")]
    [InlineData("Return target card from your graveyard to your hand.", "Recursion")]
    [InlineData("Create two 1/1 white Soldier creature tokens.", "Tokens")]
    [InlineData("Flying, lifelink", "Flying", "Lifelink")]
    public void TheRulesTextGivesTheEffects(string text, params string[] effects) =>
        Assert.Equal(effects.Order(StringComparer.Ordinal), CardEffects.Of("Some Card", text).Order(StringComparer.Ordinal));

    [Fact]
    public void ATaxOnAnOpponentsDrawIsATaxAndNotCardDraw()
    {
        var effects = CardEffects.Of("Smothering Tithe",
            "Whenever an opponent draws a card, that player may pay {2}. If the player doesn't, you create a Treasure token. (It's an artifact with \"{T}, Sacrifice this token: Add one mana of any color.\")");

        Assert.Equal(["Draw trigger", "Tax", "Tokens", "Treasure"], effects.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ATaxThatDrawsIsBothTaxAndDraw()
    {
        var effects = CardEffects.Of("Rhystic Study", "Whenever an opponent casts a spell, you may draw a card unless that player pays {1}.");

        Assert.Contains("Tax", effects);
        Assert.Contains("Draw", effects);
    }

    [Fact]
    public void ExilingAGraveyardIsNotRemoval() =>
        Assert.Equal(["Graveyard hate"], CardEffects.Of("Bojuka Bog", "Exile target player's graveyard."));

    [Fact]
    public void ReminderTextAndTheCardsOwnNameGiveNoEffect()
    {
        Assert.Empty(CardEffects.Of("Flying Men", "Flying Men can't block. (Draw a card.)"));
        Assert.Empty(CardEffects.Of("Indestructible, the Name", "Indestructible can't block."));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ACardWithoutTextHasNoEffects(string? text) => Assert.Empty(CardEffects.Of("Grizzly Bears", text));
}
