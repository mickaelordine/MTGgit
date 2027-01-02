using System.Collections.Immutable;

namespace CommanderDeckBuilder.Core;

/// \brief A solo playtest game (goldfishing): a manual virtual table that tracks the cards, never the rules.
/// \details Immutable: every action returns a new state.
public sealed record PlaytestState
{
    private const int StartingLife = 20;
    private const int CommanderStartingLife = 40;
    /// \brief Gets how many cards an opening hand has.
    public const int OpeningHandSize = 7;

    private ImmutableDictionary<PlaytestZone, ImmutableList<PlaytestCard>> _zones =
        Enum.GetValues<PlaytestZone>().ToImmutableDictionary(zone => zone, _ => ImmutableList<PlaytestCard>.Empty);

    private PlaytestState()
    {
    }

    /// \brief Gets the deck's library cards, one per copy, as the game started (for a restart and the statistics).
    public ImmutableArray<PlaytestCardInfo> DeckCards { get; private init; } = [];

    /// \brief Gets the deck's Commanders (for a restart).
    private ImmutableArray<PlaytestCardInfo> CommanderCards { get; init; } = [];

    /// \brief Gets the seed the game started from.
    public int Seed { get; private init; }

    /// \brief Gets the id the next created card (token) will get.
    private int NextInstanceId { get; init; }

    /// \brief Gets the generator of the game's next random choice.
    public PlaytestRandom Random { get; private init; }

    /// \brief Gets the library, index 0 = the top card.
    public ImmutableList<PlaytestCard> Library => Cards(PlaytestZone.Library);

    /// \brief Gets the command zone (the Commanders).
    public ImmutableList<PlaytestCard> Command => Cards(PlaytestZone.Command);

    /// \brief Gets the hand.
    public ImmutableList<PlaytestCard> Hand => Cards(PlaytestZone.Hand);

    /// \brief Gets the battlefield.
    public ImmutableList<PlaytestCard> Battlefield => Cards(PlaytestZone.Battlefield);

    /// \brief Gets the graveyard, index 0 = the top card (the last one put there).
    public ImmutableList<PlaytestCard> Graveyard => Cards(PlaytestZone.Graveyard);

    /// \brief Gets exile, index 0 = the top card.
    public ImmutableList<PlaytestCard> Exile => Cards(PlaytestZone.Exile);

    /// \brief Gets the life total (40 in Commander, 20 otherwise).
    public int Life { get; private init; }

    /// \brief Gets the turn number (0 = before the opening hand is kept).
    public int Turn { get; private init; }

    /// \brief Gets how many mulligans were taken.
    public int Mulligans { get; private init; }

    /// \brief Gets how many cards go to the bottom when the hand is kept: one per mulligan, the first one free in Commander.
    public int CardsToBottom => CommanderCards.IsEmpty ? Mulligans : Math.Max(0, Mulligans - 1);

    /// \brief Gets the stage of the game.
    public PlaytestPhase Phase { get; private init; }

    /// \brief Gets the history of the game, one readable line per action (e.g. "Turn 3: drew Lightning Bolt").
    public ImmutableList<string> Log { get; private init; } = [];

    /// \brief Gets the state before the last action (one snapshot per action), or null at the start.
    private PlaytestState? Previous { get; init; }

    /// \brief Gets what the last action could not do (e.g. the library ran out), or null; the next action clears it.
    public string? Warning { get; private init; }

    /// \brief Gets the cards of a zone.
    /// \param zone The zone.
    /// \return Its cards; for an ordered zone index 0 is the top.
    public ImmutableList<PlaytestCard> Cards(PlaytestZone zone) => _zones[zone];

    /// \brief Starts a game of a deck: its Mainboard copies make the library, its Commanders the command zone.
    /// \details Sideboard and Considering cards are not played.
    /// \param deck The deck to playtest.
    /// \param seed The seed of every random choice of the game.
    /// \return The new game.
    public static PlaytestState FromDeck(Deck deck, int seed)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return New(Copies(deck, DeckZone.Mainboard), Copies(deck, DeckZone.Commander), seed);
    }

    private static IEnumerable<PlaytestCardInfo> Copies(Deck deck, DeckZone zone) =>
        deck.Entries
            .Where(entry => entry.Zone == zone)
            .SelectMany(entry => Enumerable.Repeat(
                new PlaytestCardInfo(entry.CardName, entry.OracleId, entry.SelectedPrintingScryfallId, entry.CardTypeLine, entry.ManaValue),
                entry.Quantity));

    /// \brief Starts a game: one instance per copy, all in the library, shuffled by the seed.
    /// \param library The cards of the library, one item per copy.
    /// \param commanders The Commanders (empty outside Commander).
    /// \param seed The seed of every random choice of the game.
    /// \return The new game.
    public static PlaytestState New(IEnumerable<PlaytestCardInfo> library, IEnumerable<PlaytestCardInfo> commanders, int seed)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(commanders);
        var copies = library.ToImmutableArray();
        var leaders = commanders.ToImmutableArray();
        var command = leaders.Select((card, index) => new PlaytestCard(copies.Length + index + 1, card)).ToImmutableList();
        var (shuffled, random) = new PlaytestRandom(seed).Shuffle(copies.Select((card, index) => new PlaytestCard(index + 1, card)));
        return new PlaytestState
        {
            DeckCards = copies,
            CommanderCards = leaders,
            Seed = seed,
            Random = random,
            NextInstanceId = copies.Length + command.Count + 1,
            Life = command.IsEmpty ? StartingLife : CommanderStartingLife,
            Phase = PlaytestPhase.Mulligan,
        }
            .WithZone(PlaytestZone.Library, shuffled)
            .WithZone(PlaytestZone.Command, command);
    }

    /// \brief Restarts: a new game of the same deck, shuffled by a new seed (the log and undo history start over).
    /// \param seed The new seed.
    /// \return The new game.
    public PlaytestState Restart(int seed) => New(DeckCards, CommanderCards, seed);

    /// \brief Draws the opening hand: the top seven cards.
    /// \return The game with the opening hand.
    public PlaytestState StartGame()
    {
        var drawn = Draw(OpeningHandSize);
        return drawn.Recorded(this, "drew the opening hand", drawn.Warning);
    }

    /// \brief Takes a London mulligan: the hand goes back, the library is shuffled and seven new cards are drawn.
    /// \return The game with the new hand and one more mulligan.
    public PlaytestState Mulligan()
    {
        var handBack = MoveCards(Hand, PlaytestZone.Library);
        var redrawn = (handBack.ShuffleLibrary() with { Mulligans = Mulligans + 1 }).StartGame();
        return redrawn.Recorded(this, $"took mulligan {Mulligans + 1}", redrawn.Warning);
    }

    /// \brief Keeps the hand: CardsToBottom cards go to the bottom of the library, in the order given, and turn 1 begins.
    /// \param cardsToBottom The hand cards to put on the bottom (exactly CardsToBottom).
    /// \param onThePlay Whether you play first: on the play turn 1 skips the draw, on the draw it draws a card.
    /// \return The game in its first turn.
    public PlaytestState KeepHand(IEnumerable<int> cardsToBottom, bool onThePlay = true)
    {
        ArgumentNullException.ThrowIfNull(cardsToBottom);
        var bottom = cardsToBottom
            .Select(id => Hand.SingleOrDefault(card => card.InstanceId == id)
                ?? throw new ArgumentException($"Card {id} is not in the hand.", nameof(cardsToBottom)))
            .ToArray();
        if (bottom.Distinct().Count() != bottom.Length)
        {
            throw new ArgumentException("Each card can go to the bottom only once.", nameof(cardsToBottom));
        }

        if (bottom.Length != CardsToBottom)
        {
            throw new ArgumentException($"Put exactly {CardsToBottom} card(s) on the bottom.", nameof(cardsToBottom));
        }

        var kept = (this with { Phase = PlaytestPhase.Playing, Turn = 1 }).MoveCards(bottom, PlaytestZone.Library, PlaytestPosition.Bottom);
        var started = onThePlay ? kept : kept.Draw();
        return started.Recorded(this, $"kept {Hand.Count - bottom.Length} card(s) " + (onThePlay ? "on the play" : "on the draw"), started.Warning);
    }

    /// \brief Moves a card to another zone (or to another place in its own zone).
    /// \param instanceId The card to move.
    /// \param toZone The destination zone.
    /// \param position Top or bottom of a pile (library, graveyard, exile); other zones add the card at the end.
    /// \return The game with the card moved.
    public PlaytestState MoveCard(int instanceId, PlaytestZone toZone, PlaytestPosition position = PlaytestPosition.Top)
    {
        var (from, card) = Locate(instanceId);
        var removed = WithZone(from, Cards(from).Remove(card));
        if (from == PlaytestZone.Battlefield && toZone != PlaytestZone.Battlefield)
        {
            if (card.IsToken)
            {
                return removed.Recorded(this, $"{card.Card.Name} token left the battlefield");
            }

            card = LeftTheBattlefield(card);
        }

        if (toZone == PlaytestZone.Battlefield && from != PlaytestZone.Battlefield)
        {
            card = card with { Position = removed.FreeSlot() };
        }

        var destination = removed.Cards(toZone);
        var onTop = IsPile(toZone) && position == PlaytestPosition.Top;
        return removed
            .WithZone(toZone, onTop ? destination.Insert(0, card) : destination.Add(card))
            .Recorded(this, $"moved {card.Card.Name} to the {toZone}" + (IsPile(toZone) && !onTop ? " (bottom)" : string.Empty));
    }

    /// \brief Puts a card at a point of the battlefield table.
    /// \param instanceId The card (in any zone).
    /// \param at Where its top-left corner goes.
    /// \return The game with the card there.
    public PlaytestState PlaceOnBattlefield(int instanceId, PlaytestPoint at)
    {
        var alreadyThere = Locate(instanceId).Zone == PlaytestZone.Battlefield;
        var entered = MoveCard(instanceId, PlaytestZone.Battlefield);
        var card = entered.Battlefield.Find(candidate => candidate.InstanceId == instanceId)!;
        return entered
            .WithZone(PlaytestZone.Battlefield, entered.Battlefield.Replace(card, card with { Position = PlaytestTable.Inside(at, card.Tapped) }))
            .Recorded(this, $"moved {card.Card.Name} " + (alreadyThere ? "on the battlefield" : "to the Battlefield"));
    }

    /// \brief Puts every permanent back in slot order, row by row, in the order of the battlefield.
    /// \return The game with a tidy battlefield.
    public PlaytestState TidyUpBattlefield() =>
        WithZone(PlaytestZone.Battlefield, Battlefield.Select((card, index) => card with { Position = PlaytestTable.Slot(index) }).ToImmutableList())
            .Recorded(this, "tidied up the battlefield");

    /// \brief Gets the first slot of the table with no card on it (the first slot when every slot is taken).
    private PlaytestPoint FreeSlot()
    {
        var slots = Enumerable.Range(0, PlaytestTable.Columns * PlaytestTable.Rows).Select(PlaytestTable.Slot);
        return slots.FirstOrDefault(slot => !Battlefield.Exists(card =>
            card.Position is { } position && PlaytestTable.Covers(position, card.Tapped, slot)), PlaytestTable.Slot(0));
    }

    /// \brief Gets a card as it is once it has left the battlefield: untapped, front face up and without counters.
    private static PlaytestCard LeftTheBattlefield(PlaytestCard card) =>
        card with { Tapped = false, Transformed = false, Counters = card.Counters.Clear(), Position = null };

    /// \brief Moves cards one at a time, in the order given.
    private PlaytestState MoveCards(IEnumerable<PlaytestCard> cards, PlaytestZone toZone, PlaytestPosition position = PlaytestPosition.Top) =>
        MoveCards(cards.Select(card => card.InstanceId), toZone, position);

    /// \brief Moves cards one at a time, in the order given.
    private PlaytestState MoveCards(IEnumerable<int> instanceIds, PlaytestZone toZone, PlaytestPosition position = PlaytestPosition.Top) =>
        instanceIds.Aggregate(this, (game, id) => game.MoveCard(id, toZone, position));

    /// \brief Draws cards from the top of the library; an empty library stops the draw with a warning instead of failing.
    /// \param count How many cards to draw.
    /// \return The game with the cards in hand.
    public PlaytestState Draw(int count = 1)
    {
        var cards = Library.Take(count).ToArray();
        var warning = Library.Count < count ? $"The library is empty: drew {Library.Count} of {count} card(s)." : null;
        return MoveCards(cards, PlaytestZone.Hand).Recorded(this, $"drew {Names(cards)}", warning);
    }

    /// \brief Mills cards: the top cards of the library go to the graveyard, one at a time (the last one ends on top).
    /// \param count How many cards to mill (an emptier library mills what it has).
    /// \return The game with the cards in the graveyard.
    public PlaytestState Mill(int count)
    {
        var cards = Library.Take(count).ToArray();
        return MoveCards(cards, PlaytestZone.Graveyard).Recorded(this, $"milled {Names(cards)}");
    }

    /// \brief Shuffles the library with the game's seeded generator.
    /// \return The game with the library shuffled.
    public PlaytestState ShuffleLibrary()
    {
        var (library, random) = Random.Shuffle(Library);
        return (this with { Random = random }).WithZone(PlaytestZone.Library, library).Recorded(this, "shuffled the library");
    }

    /// \brief Looks at the top cards of the library without changing the game.
    /// \param count How many cards to look at.
    /// \return The top cards, top first.
    public IReadOnlyList<PlaytestCard> Peek(int count) => Library.Take(count).ToArray();

    /// \brief Scries the top cards: the ones kept go back on top in the order chosen, the others to the bottom in the order given.
    /// \param top The cards kept on top, top first.
    /// \param bottom The cards sent to the bottom.
    /// \return The game with the library reordered.
    public PlaytestState Scry(IEnumerable<int> top, IEnumerable<int> bottom)
    {
        ArgumentNullException.ThrowIfNull(top);
        ArgumentNullException.ThrowIfNull(bottom);
        var kept = top.ToArray();
        var sent = bottom.ToArray();
        var scried = kept.Concat(sent).ToArray();
        if (!scried.Order().SequenceEqual(Library.Take(scried.Length).Select(card => card.InstanceId).Order()))
        {
            throw new ArgumentException($"Scry {scried.Length} means choosing for each of the top {scried.Length} cards exactly once.", nameof(top));
        }

        var onTop = MoveCards(kept.Reverse(), PlaytestZone.Library);
        return onTop.MoveCards(sent, PlaytestZone.Library, PlaytestPosition.Bottom)
            .Recorded(this, $"scried {scried.Length}: {kept.Length} on top, {sent.Length} on the bottom");
    }

    /// \brief Searches the library: every card, by name.
    /// \return The library cards sorted by name.
    public IReadOnlyList<PlaytestCard> SearchLibrary() =>
        Library.OrderBy(card => card.Card.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    /// \brief Takes a card found by a library search and puts it in a zone, then shuffles the library if asked.
    /// \param instanceId The card found.
    /// \param toZone Where it goes (hand, battlefield, …).
    /// \param shuffle Whether the library is shuffled afterwards.
    /// \return The game with the card taken.
    public PlaytestState TakeFromLibrary(int instanceId, PlaytestZone toZone, bool shuffle = true)
    {
        if (!Library.Exists(card => card.InstanceId == instanceId))
        {
            throw new ArgumentException($"Card {instanceId} is not in the library.", nameof(instanceId));
        }

        var taken = MoveCard(instanceId, toZone);
        return (shuffle ? taken.ShuffleLibrary() : taken)
            .Recorded(this, $"searched the library for {Locate(instanceId).Card.Card.Name}" + (shuffle ? " and shuffled" : string.Empty));
    }

    /// \brief Taps a card (on the battlefield it stays inside the table once turned).
    /// \param instanceId The card.
    /// \return The game with the card tapped.
    public PlaytestState Tap(int instanceId) => ChangeCard(instanceId, "tapped", card =>
        card with { Tapped = true, Position = card.Position is { } position ? PlaytestTable.Inside(position, tapped: true) : null });

    /// \brief Untaps a card.
    /// \param instanceId The card.
    /// \return The game with the card untapped.
    public PlaytestState Untap(int instanceId) => ChangeCard(instanceId, "untapped", card => card with { Tapped = false });

    /// \brief Turns a card face down, or back face up.
    /// \param instanceId The card (on the battlefield, in exile, …).
    /// \return The game with the card turned over.
    public PlaytestState ToggleFaceDown(int instanceId) =>
        ChangeCard(instanceId, "turned over", card => card with { FaceDown = !card.FaceDown });

    /// \brief Transforms a double-faced card (its back face shows), or turns it back to its front face.
    /// \param instanceId The card.
    /// \return The game with the card's other face up.
    public PlaytestState Transform(int instanceId) =>
        ChangeCard(instanceId, "transformed", card => card with { Transformed = !card.Transformed });

    /// \brief Adds (or with a negative delta removes) counters of a type on a card.
    /// \param instanceId The card.
    /// \param type The counter type (e.g. "+1/+1", "loyalty").
    /// \param delta How many to add.
    /// \return The game with the counters changed (the same game when removing a type the card does not have).
    public PlaytestState AddCounter(int instanceId, string type, int delta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        if (delta < 0 && !Locate(instanceId).Card.Counters.ContainsKey(type))
        {
            return this;
        }

        return ChangeCard(instanceId, $"{delta:+0;-0} {type} counter(s) on", card =>
        {
            var count = card.Counters.GetValueOrDefault(type) + delta;
            return card with { Counters = count > 0 ? card.Counters.SetItem(type, count) : card.Counters.Remove(type) };
        });
    }

    /// \brief Creates tokens on the battlefield.
    /// \param name The token name (e.g. "Goblin", "Treasure").
    /// \param powerToughness Its power/toughness (e.g. "1/1"; null or empty for a noncreature).
    /// \param quantity How many tokens.
    /// \return The game with the tokens.
    public PlaytestState CreateToken(string name, string? powerToughness, int quantity = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        return CreateToken(new PlaytestCardInfo(name, string.Empty, string.Empty, "Token", 0, string.IsNullOrWhiteSpace(powerToughness) ? null : powerToughness), quantity);
    }

    /// \brief Creates tokens of a known kind (e.g. a token the deck makes, with its type line and picture) on the battlefield.
    /// \param token What the token is.
    /// \param quantity How many tokens.
    /// \return The game with the tokens.
    public PlaytestState CreateToken(PlaytestCardInfo token, int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        var tokens = Enumerable.Range(NextInstanceId, quantity).Select(id => new PlaytestCard(id, token) { IsToken = true });
        return tokens
            .Aggregate(this with { NextInstanceId = NextInstanceId + quantity }, (game, token) =>
                game.WithZone(PlaytestZone.Battlefield, game.Battlefield.Add(token with { Position = game.FreeSlot() })))
            .Recorded(this, $"created {quantity} {token.Name} token(s)");
    }

    /// \brief Starts the next turn: the turn number goes up, every permanent untaps and a card is drawn.
    /// \return The game in its next turn.
    public PlaytestState NextTurn()
    {
        var next = (this with { Turn = Turn + 1 }).UntapAll().Draw();
        return next.Recorded(this, "next turn", next.Warning);
    }

    /// \brief Untaps every permanent.
    /// \return The game with nothing tapped on the battlefield.
    public PlaytestState UntapAll() =>
        WithZone(PlaytestZone.Battlefield, Battlefield.Select(card => card with { Tapped = false }).ToImmutableList())
            .Recorded(this, "untapped everything");

    /// \brief Changes the life total.
    /// \param delta The life gained (positive) or lost (negative).
    /// \return The game with the new life total.
    public PlaytestState ChangeLife(int delta) => (this with { Life = Life + delta }).Recorded(this, $"life {Life + delta} ({delta:+0;-0})");

    /// \brief Replaces a card by a changed copy, in the same place of the same zone.
    private PlaytestState ChangeCard(int instanceId, string verb, Func<PlaytestCard, PlaytestCard> change)
    {
        var (zone, card) = Locate(instanceId);
        return WithZone(zone, Cards(zone).Replace(card, change(card))).Recorded(this, $"{verb} {card.Card.Name}");
    }

    /// \brief Gets this state as the result of an action taken from another: one more log line, written with this state's turn.
    /// \param origin The state the action was taken from.
    /// \param description What the action did (e.g. "drew Lightning Bolt").
    /// \param warning What the action could not do, or null: a warning lasts only until the next action.
    private PlaytestState Recorded(PlaytestState origin, string description, string? warning = null) =>
        this with { Log = origin.Log.Add($"Turn {Turn}: {description}"), Previous = origin, Warning = warning };

    /// \brief Does one action on many cards as a single action of the game: one log line (what was done to each card)
    /// and one undo step.
    /// \param instanceIds The cards, in order.
    /// \param action What to do to each card.
    /// \return The game after the action on every card (this game when no card changed; only the last warning is kept).
    public PlaytestState Together(IReadOnlyCollection<int> instanceIds, Func<PlaytestState, int, PlaytestState> action)
    {
        ArgumentNullException.ThrowIfNull(instanceIds);
        ArgumentNullException.ThrowIfNull(action);
        if (instanceIds.Count == 0)
        {
            return this;
        }

        var done = instanceIds.Aggregate(this, action);
        if (done.Log.Count == Log.Count)
        {
            return this;
        }

        var lines = done.Log.Skip(Log.Count).Select(line => line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..]);
        return done.Recorded(this, string.Join("; ", lines), done.Warning);
    }

    /// \brief Undoes the last action.
    /// \return The state before it (this state when nothing was done yet).
    public PlaytestState Undo() => Previous ?? this;

    /// \brief Gets the names of cards as one readable list.
    private static string Names(IEnumerable<PlaytestCard> cards) => string.Join(", ", cards.Select(card => card.Card.Name));

    /// \brief Finds a card of the game.
    /// \param instanceId The card.
    /// \brief Gets a card of the game, wherever it is.
    /// \param instanceId The card.
    /// \return The card.
    public PlaytestCard CardOf(int instanceId) => Locate(instanceId).Card;

    /// \return Its zone and the card.
    private (PlaytestZone Zone, PlaytestCard Card) Locate(int instanceId)
    {
        foreach (var (zone, cards) in _zones)
        {
            if (cards.Find(card => card.InstanceId == instanceId) is { } card)
            {
                return (zone, card);
            }
        }

        throw new ArgumentException($"Card {instanceId} is not in the game.", nameof(instanceId));
    }

    /// \brief Gets whether a zone is a pile with a top (library, graveyard, exile), where a card arrives on top.
    private static bool IsPile(PlaytestZone zone) =>
        zone is PlaytestZone.Library or PlaytestZone.Graveyard or PlaytestZone.Exile;

    private PlaytestState WithZone(PlaytestZone zone, ImmutableList<PlaytestCard> cards) =>
        this with { _zones = _zones.SetItem(zone, cards) };
}
