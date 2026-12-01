module Tests

open Xunit
open FeedViewer.Domain.Models
open FeedViewer.Infrastructure.Services
open FeedViewer.Application
open FeedViewer.Application.Types

[<Fact>]
let ``Description text removes html and decodes entities`` () =
    let result = TextUtilities.toPlainText "<p>Hello&nbsp;<strong>world</strong></p>"
    Assert.Equal("Hello world", result)

[<Fact>]
let ``Description text handles empty input`` () =
    Assert.Equal("", TextUtilities.toPlainText "")

[<Fact>]
let ``Icon extension recognizes common formats`` () =
    let formats =
        [ [| 0xFFuy; 0xD8uy; 0xFFuy; 0xE0uy |], ".jpg"
          [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy |], ".png"
          [| 0x47uy; 0x49uy; 0x46uy; 0x38uy |], ".gif"
          [| 0x00uy; 0x00uy; 0x01uy; 0x00uy |], ".ico"
          [| 0x42uy; 0x4Duy; 0uy; 0uy |], ".bmp"
          [| 0x57uy; 0x45uy; 0x42uy; 0x50uy |], ".webp" ]

    for bytes, expected in formats do
        Assert.Equal(Some expected, IconUtilities.getExtension bytes)

[<Fact>]
let ``Icon extension rejects unknown data`` () =
    match IconUtilities.getExtension [| 1uy; 2uy; 3uy |] with
    | None -> ()
    | Some value -> Assert.Fail($"Unexpected extension: {value}")

[<Fact>]
let ``Feed offset starts at zero for initial load`` () =
    Assert.Equal(0, PageUtilities.getFeedOffset(true, Some [ Unchecked.defaultof<ChannelItem>; Unchecked.defaultof<ChannelItem> ]))

[<Fact>]
let ``Feed offset uses loaded item count for subsequent load`` () =
    let items = [ Unchecked.defaultof<ChannelItem>; Unchecked.defaultof<ChannelItem> ]
    Assert.Equal(2, PageUtilities.getFeedOffset(false, Some items))

[<Fact>]
let ``Search input enables only valid lengths`` () =
    Assert.False(PageUtilities.getSearchEnabled "")
    Assert.True(PageUtilities.getSearchEnabled "abc")
    Assert.True(PageUtilities.getSearchEnabled "rss")
    Assert.False(PageUtilities.getSearchEnabled("x" |> Seq.replicate 36 |> String.concat ""))

[<Fact>]
let ``HTTP URL validation accepts only absolute HTTP URLs`` () =
    Assert.True(PageUtilities.isAbsoluteHttpUrl "https://example.com/feed")
    Assert.True(PageUtilities.isAbsoluteHttpUrl "http://example.com/feed")
    Assert.False(PageUtilities.isAbsoluteHttpUrl "example.com/feed")
    Assert.False(PageUtilities.isAbsoluteHttpUrl "ftp://example.com/feed")

[<Fact>]
let ``Next and previous navigation stay within the item list`` () =
    let first = ChannelItem(1L, 1, "1", "", None, None, None, None, None, false, false, false, false, None)
    let second = ChannelItem(2L, 1, "2", "", None, None, None, None, None, false, false, false, false, None)
    let third = ChannelItem(3L, 1, "3", "", None, None, None, None, None, false, false, false, false, None)
    let items = [ first; second; third ]

    Assert.Equal(Some second, PageUtilities.getNextItem(items, first))
    Assert.Equal(Some second, PageUtilities.getPreviousItem(items, third))
    Assert.True(PageUtilities.getPreviousItem(items, first).IsNone)
    Assert.True(PageUtilities.getNextItem(items, third).IsNone)

[<Fact>]
let ``Delete selection chooses the next item or previous fallback`` () =
    let first = ChannelItem(1L, 1, "1", "", None, None, None, None, None, false, false, false, false, None)
    let second = ChannelItem(2L, 1, "2", "", None, None, None, None, None, false, false, false, false, None)
    let third = ChannelItem(3L, 1, "3", "", None, None, None, None, None, false, false, false, false, None)

    Assert.Equal(Some third, PageUtilities.getItemAfterDelete [ first; second; third ] second)
    Assert.Equal(Some second, PageUtilities.getItemAfterDelete [ first; second; third ] third)

[<Fact>]
let ``Read and favorite actions update item state`` () =
    let item = ChannelItem(1L, 1, "1", "", None, None, None, None, None, false, false, false, false, None)

    let readState = PageUtilities.setRead item true
    let favoriteState = PageUtilities.setFavorite item true
    let readLaterState = PageUtilities.setReadLater item true
    let deletedState = PageUtilities.deleteItem item

    Assert.True(readState.IsRead)
    Assert.True(favoriteState.IsFavorite)
    Assert.True(readLaterState.IsReadLater)
    Assert.True(deletedState.IsDeleted)
    Assert.True(deletedState.IsRead)

[<Fact>]
let ``View model contains page state`` () =
    let viewModel =
        PageUtilities.getViewModel
            "Favorites"
            4
            (LoadedFeedItemsList [])
            NotSelected
            false

    Assert.Equal("Favorites", viewModel.Title)
    Assert.Equal(4, viewModel.Count)
    Assert.False(viewModel.IsSynchronizing)

[<Fact>]
let ``Page title uses context names`` () =
    let title =
        PageUtilities.getPageTitle
            AllUnread
            "All"
            "Read later"
            "Favorites"
            "Recently read"
            "Search"
            None
            None
            None

    Assert.Equal("All", title)
