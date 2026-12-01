namespace FeedViewer.Application

module Types =
    open Microsoft.Extensions.Localization
    open Microsoft.FluentUI.AspNetCore.Components
    open FSharp.Data.Adaptive
    open Fun.Blazor
    open FeedViewer.Domain.Models
    open System

    type ChannelId =
        | AllUnread
        | ReadLater
        | Starred
        | RecentlyRead
        | ByGroupId of int
        | ByChannelId of int
        | ByCategoryId of int
        | BySearchString of string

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
        {
            Title: string
            Count: int
            FeedItems: FeedItemsState
            SelectedItem: SelectedChannelItem
            IsSynchronizing: bool
        }

    type ChannelItemActionState =
        {
            IsRead: bool
            IsReadLater: bool
            IsFavorite: bool
            IsDeleted: bool
        }

    type IChannelItemActionHandler =
        abstract member SetRead: ChannelItem * bool -> ChannelItemActionState
        abstract member SetReadLater: ChannelItem * bool -> ChannelItemActionState
        abstract member SetFavorite: ChannelItem * bool -> ChannelItemActionState
        abstract member Delete: ChannelItem -> ChannelItemActionState
        abstract member MarkAllRead: ChannelId -> unit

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
        member store.IsSettingsOpen = store.CreateCVal(nameof store.IsSettingsOpen, false)
        member store.Theme = store.CreateCVal(nameof store.Theme, DesignThemeModes.Light)

        member store.AccentColor =
            store.CreateCVal(nameof store.AccentColor, OfficeColor.Default)

        member store.LeftPaneWidth = store.CreateCVal(nameof store.LeftPaneWidth, 350)

        member store.ExpandedNavGroupCount =
            store.CreateCVal(nameof store.ExpandedNavGroupCount, 0)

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
            store.CreateCVal(nameof store.CurrentChannelId, AllUnread)

        member store.CurrentIsRead = store.CreateCVal(nameof store.CurrentIsRead, false)

        member store.CurrentIsReadLater =
            store.CreateCVal(nameof store.CurrentIsReadLater, false)

        member store.CurrentIsFavorite =
            store.CreateCVal(nameof store.CurrentIsFavorite, false)

        member store.CountItems = store.CreateCVal(nameof store.CountItems, 0)
        member store.ContentPageViewModel =
            store.CreateCVal(
                nameof store.ContentPageViewModel,
                {
                    Title = ""
                    Count = 0
                    FeedItems = NotLoadedFeedItemsList
                    SelectedItem = NotSelected
                    IsSynchronizing = false
                }
            )
        member store.SearchString = store.CreateCVal(nameof store.SearchString, "")
        member store.SearchEnabled = store.CreateCVal(nameof store.SearchEnabled, false)
        member store.Limit = store.CreateCVal(nameof store.Limit, 50)
