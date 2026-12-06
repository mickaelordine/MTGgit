using CommanderDeckBuilder.Core;

using static CommanderDeckBuilder.Tests.Cards;

namespace CommanderDeckBuilder.Tests;

public sealed class CommanderPairingTests
{
    [Fact]
    public void TwoPartnersPairAsPartners()
    {
        Assert.Equal(DeckCommanderMechanic.Partner, CommanderPairing.SecondaryMechanic(Tymna, Kraum));
    }

    [Fact]
    public void ACommanderWithoutPairingAbilityAllowsNoSecondCommander()
    {
        Assert.False(CommanderPairing.AllowsSecondCommander(Krenko));
        Assert.Null(CommanderPairing.SecondaryMechanic(Tymna, Krenko));
        Assert.Null(CommanderPairing.SecondaryMechanic(Krenko, Tymna));
    }

    [Fact]
    public void PartnerWithPairsOnlyWithTheNamedCard()
    {
        Assert.True(CommanderPairing.AllowsSecondCommander(Pir));
        Assert.Equal(DeckCommanderMechanic.Partner, CommanderPairing.SecondaryMechanic(Pir, Toothy));
        Assert.Null(CommanderPairing.SecondaryMechanic(Pir, Tymna));
        Assert.Null(CommanderPairing.SecondaryMechanic(Tymna, Pir));
    }

    [Fact]
    public void PartnerVariantsPairOnlyWithTheSameVariant()
    {
        var survivorA = Commander("Survivor A", "W", oracleText: "Partner—Survivors (You can have two commanders if both have this ability.)");
        var survivorB = Commander("Survivor B", "G", oracleText: "Partner—Survivors (You can have two commanders if both have this ability.)");
        var father = Commander("Father", "R", oracleText: "Partner—Father & son (You can have two commanders if both have this ability.)");

        Assert.Equal(DeckCommanderMechanic.Partner, CommanderPairing.SecondaryMechanic(survivorA, survivorB));
        Assert.Null(CommanderPairing.SecondaryMechanic(survivorA, father));
        Assert.Null(CommanderPairing.SecondaryMechanic(survivorA, Tymna));
    }

    [Fact]
    public void FriendsForeverPairsOnlyWithFriendsForever()
    {
        var friendA = Commander("Friend A", "U", oracleText: "Friends forever (You can have two commanders if both have friends forever.)");
        var friendB = Commander("Friend B", "B", oracleText: "Friends forever (You can have two commanders if both have friends forever.)");

        Assert.Equal(DeckCommanderMechanic.Partner, CommanderPairing.SecondaryMechanic(friendA, friendB));
        Assert.Null(CommanderPairing.SecondaryMechanic(friendA, Tymna));
    }

    [Fact]
    public void ChooseABackgroundPairsWithABackgroundInEitherOrder()
    {
        Assert.Equal(DeckCommanderMechanic.Background, CommanderPairing.SecondaryMechanic(Wilson, RaisedByGiants));
        Assert.Equal(DeckCommanderMechanic.Background, CommanderPairing.SecondaryMechanic(RaisedByGiants, Wilson));
        Assert.True(CommanderPairing.AllowsSecondCommander(RaisedByGiants));
        Assert.Null(CommanderPairing.SecondaryMechanic(Wilson, Tymna));
    }

    [Fact]
    public void DoctorsCompanionPairsWithADoctorInEitherOrder()
    {
        Assert.Equal(DeckCommanderMechanic.DoctorsCompanion, CommanderPairing.SecondaryMechanic(FourteenthDoctor, DonnaNoble));
        Assert.Equal(DeckCommanderMechanic.DoctorsCompanion, CommanderPairing.SecondaryMechanic(DonnaNoble, FourteenthDoctor));
        Assert.Null(CommanderPairing.SecondaryMechanic(DonnaNoble, Tymna));
    }

    [Fact]
    public void ACommanderNeverPairsWithItself()
    {
        Assert.Null(CommanderPairing.SecondaryMechanic(Tymna, Tymna));
    }

    [Fact]
    public void PartnerIsRecognizedInsideAKeywordList()
    {
        var card = Commander("Keyword Soup", "U", oracleText: "Flying, partner");

        Assert.True(CommanderPairing.AllowsSecondCommander(card));
    }

    [Fact]
    public void RulesTextThatOnlyMentionsPartnerDoesNotGrantIt()
    {
        var card = Commander("Matchmaker", "W", oracleText: "Each partner you control gets +1/+1. (A partner is just a friend.)");

        Assert.False(CommanderPairing.AllowsSecondCommander(card));
    }

    [Fact]
    public void ADeckStartsFromAPrimaryCommanderAndALegalPartner()
    {
        var deck = CommanderPairing.CreateDeck(Tymna, Kraum);

        Assert.Equal(new DeckCommander("Tymna the Weaver", ColorIdentity.Parse("W,B")), deck.PrimaryCommander);
        Assert.Equal(DeckCommanderMechanic.Partner, deck.SecondaryCommander!.Mechanic);
        Assert.Equal(ColorIdentity.Parse("W,U,B,R"), deck.EffectiveColorIdentity);
        Assert.Null(CommanderPairing.CreateDeck(Krenko, null).SecondaryCommander);
    }

    [Fact]
    public void ADeckCannotStartFromAnIllegalPair()
    {
        var error = Assert.Throws<ArgumentException>(() => CommanderPairing.CreateDeck(Tymna, Krenko));

        Assert.StartsWith("Krenko, Mob Boss cannot pair with Tymna the Weaver.", error.Message);
    }

    [Fact]
    public void TheCommandersOfADeckAreThePrimaryThenTheSecondary()
    {
        Assert.Equal(["Tymna the Weaver", "Kraum, Ludevic's Opus"], CommanderPairing.CreateDeck(Tymna, Kraum).Commanders.Select(commander => commander.Name));
        Assert.Equal(["Krenko, Mob Boss"], CommanderPairing.CreateDeck(Krenko, null).Commanders.Select(commander => commander.Name));
    }
}
