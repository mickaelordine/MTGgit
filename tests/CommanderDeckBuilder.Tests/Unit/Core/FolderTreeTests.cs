using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class FolderTreeTests
{
    private static readonly DeckFolder Cedh = new(Guid.Parse("00000000-0000-0000-0000-0000000000c1"), "cEDH", null);
    private static readonly DeckFolder Turbo = new(Guid.Parse("00000000-0000-0000-0000-0000000000c2"), "Turbo", Cedh.Id);
    private static readonly DeckFolder Stax = new(Guid.Parse("00000000-0000-0000-0000-0000000000c3"), "stax", Cedh.Id);
    private static readonly DeckFolder Casual = new(Guid.Parse("00000000-0000-0000-0000-0000000000c4"), "Casual", null);

    private static readonly FolderTree Tree = new([Turbo, Cedh, Stax, Casual]);

    [Fact]
    public void SubFoldersAreListedByName()
    {
        Assert.Equal([Casual, Cedh], Tree.ChildrenOf(null));
        Assert.Equal([Stax, Turbo], Tree.ChildrenOf(Cedh.Id));
        Assert.Empty(Tree.ChildrenOf(Turbo.Id));
    }

    [Fact]
    public void ThePathOfAFolderStartsBelowTheRoot()
    {
        Assert.Equal([Cedh, Turbo], Tree.PathTo(Turbo.Id));
        Assert.Empty(Tree.PathTo(null));
    }

    [Fact]
    public void AFolderNameShowsItsWholePath()
    {
        Assert.Equal("cEDH / Turbo", Tree.PathName(Turbo.Id));
        Assert.Equal("All decks", Tree.PathName(null));
    }

    [Fact]
    public void AFolderCannotMoveIntoItselfOrADescendant()
    {
        Assert.False(Tree.CanMove(Cedh.Id, Cedh.Id));
        Assert.False(Tree.CanMove(Cedh.Id, Turbo.Id));
        Assert.True(Tree.CanMove(Turbo.Id, Casual.Id));
        Assert.True(Tree.CanMove(Turbo.Id, null));
    }

    [Fact]
    public void AFolderNameIsTrimmedAndCannotBeBlankWhateverWayTheFolderIsBuilt()
    {
        Assert.Equal("Turbo", new DeckFolder(Guid.NewGuid(), "  Turbo ", null).Name);
        Assert.Equal("Combo", (Turbo with { Name = " Combo  " }).Name);
        var error = Assert.Throws<ArgumentException>(() => new DeckFolder(Guid.NewGuid(), "   ", null));
        Assert.Equal("A folder needs a name.", error.Message);
        Assert.Throws<ArgumentException>(() => Turbo with { Name = "" });
    }

    [Fact]
    public void MovingAFolderGivesItItsNewParent()
    {
        Assert.Equal(Turbo with { ParentId = Casual.Id }, Tree.Move(Turbo.Id, Casual.Id));
        Assert.Equal(Turbo with { ParentId = null }, Tree.Move(Turbo.Id, null));
    }

    [Fact]
    public void MovingAFolderIntoItselfOrADescendantIsRefused()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Tree.Move(Cedh.Id, Turbo.Id));

        Assert.Equal("cEDH cannot move into itself or one of its sub-folders.", error.Message);
        Assert.Throws<InvalidOperationException>(() => Tree.Move(Cedh.Id, Cedh.Id));
    }

    [Fact]
    public void AFolderIsFoundById()
    {
        Assert.Equal(Turbo, Tree.Find(Turbo.Id));
        Assert.Null(Tree.Find(Guid.NewGuid()));
    }
}
