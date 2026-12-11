namespace FeedViewer.Application

module Types =
    open Microsoft.FluentUI.AspNetCore.Components
    open Fun.Blazor
    open FeedViewer.Domain.Models

    type SelectedChannelItem =
        | NotSelected
        | Selected of ChannelItem

    type FeedGroups =
        | NotLoadedChannelGroupList
        | LoadedChannelGroupList of ChannelGroup list

    type SelectedFeedGroup =
        | NotSelectedGroup
        | SelectedGroup of ChannelGroup

    type FeedChannels =
        | NotLoadedChannelsList
        | LoadedChannelsList of Channel list

    type SelectedFeedChannel =
        | NotSelectedChannel
        | SelectedChannel of Channel

    type FeedItemsState =
        | NotLoadedFeedItemsList
        | LoadedFeedItemsList of ChannelItem list

    type ContentPageViewModel =
        { Title: string
          Count: int
          FeedItems: FeedItemsState
          SelectedItem: SelectedChannelItem
          IsSynchronizing: bool }

    type ContentPageIcon =
        | AllUnreadIcon
        | ReadLaterIcon
        | StarredIcon
        | RecentlyReadIcon
        | ChannelIcon of Channel option
        | GroupIcon
        | CategoryIcon
        | SearchIcon

    type IShareStore with
        member store.Count = store.CreateCVal(nameof store.Count, 0)
        member store.IsMenuOpen = store.CreateCVal(nameof store.IsMenuOpen, true)
        member store.IsLoading = store.CreateCVal(nameof store.IsLoading, false)
        member store.IsFirstLoading = store.CreateCVal(nameof store.IsFirstLoading, true)
        member store.Theme = store.CreateCVal(nameof store.Theme, ThemeMode.Light)

        member store.AccentColor = store.CreateCVal(nameof store.AccentColor, "#036ac4")

        member store.LeftPaneWidth = store.CreateCVal(nameof store.LeftPaneWidth, 420)

        member store.SelectedChannelItem =
            store.CreateCVal(nameof store.SelectedChannelItem, NotSelected)

        member store.FeedGroups =
            store.CreateCVal(nameof store.FeedGroups, NotLoadedChannelGroupList)

        member store.SelectedFeedGroup =
            store.CreateCVal(nameof store.SelectedFeedGroup, NotSelectedGroup)

        member store.FeedChannels =
            store.CreateCVal(nameof store.FeedChannels, NotLoadedChannelsList)

        member store.SelectedFeedChannel =
            store.CreateCVal(nameof store.SelectedFeedChannel, NotSelectedChannel)

        member store.FeedItems =
            store.CreateCVal(nameof store.FeedItems, NotLoadedFeedItemsList)

        member store.CurrentChannelId =
            store.CreateCVal(nameof store.CurrentChannelId, FeedViewer.Infrastructure.Services.AllUnread)

        member store.CurrentIsRead = store.CreateCVal(nameof store.CurrentIsRead, false)

        member store.CurrentIsReadLater =
            store.CreateCVal(nameof store.CurrentIsReadLater, false)

        member store.CurrentIsFavorite =
            store.CreateCVal(nameof store.CurrentIsFavorite, false)

        member store.CountItems = store.CreateCVal(nameof store.CountItems, 0)

        member store.ContentPageViewModel =
            store.CreateCVal(
                nameof store.ContentPageViewModel,
                { Title = ""
                  Count = 0
                  FeedItems = NotLoadedFeedItemsList
                  SelectedItem = NotSelected
                  IsSynchronizing = false }
            )

        member store.SearchString = store.CreateCVal(nameof store.SearchString, "")
        member store.SearchEnabled = store.CreateCVal(nameof store.SearchEnabled, false)
        member store.Limit = store.CreateCVal(nameof store.Limit, 50)
        member store.NavMenuVersion = store.CreateCVal(nameof store.NavMenuVersion, 0)
        member store.CultureName = store.CreateCVal(nameof store.CultureName, "en-US")
