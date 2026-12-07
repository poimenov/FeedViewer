namespace FeedViewer.Application
open System.Diagnostics

module PageUtilities =
    open System
    open System.Diagnostics
    open FeedViewer.Domain.Models
    open FeedViewer.Data.DataAccess
    open FeedViewer.Application.Types

    let getFeedOffset (isInitial: bool, loadedItems: ChannelItem list option) =
        if isInitial then
            0
        else
            loadedItems |> Option.map List.length |> Option.defaultValue 0

    let appendFeedItems
        (isInitial: bool)
        (existingItems: ChannelItem list)
        (newItems: ChannelItem list)
        =
        if isInitial then
            LoadedFeedItemsList newItems
        elif newItems.Length > 0 then
            let combined = existingItems @ newItems
            LoadedFeedItemsList(combined |> List.sortByDescending (fun item -> item.PublishingDate))
        else
            LoadedFeedItemsList existingItems

    let getSearchEnabled (searchString: string) =
        let length = searchString.Trim().Length
        length > 2 && length < 36

    let getNextItem (items: ChannelItem list, selected: ChannelItem) =
        items
        |> List.tryFindIndex ((=) selected)
        |> Option.bind (fun index -> items |> List.tryItem (index + 1))

    let getPreviousItem (items: ChannelItem list, selected: ChannelItem) =
        items
        |> List.tryFindIndex ((=) selected)
        |> Option.bind (fun index ->
            if index > 0 then
                items |> List.tryItem (index - 1)
            else
                None)

    let getItemAfterDelete
        (items: ChannelItem list)
        (deletedItem: ChannelItem)
        =
        match items |> List.tryFindIndex ((=) deletedItem) with
        | None -> None
        | Some index ->
            let remaining = items |> List.removeAt index

            remaining
            |> List.tryItem index
            |> Option.orElse (if index > 0 then remaining |> List.tryItem (index - 1) else None)

    let getItemContent (item: ChannelItem option) =
        match item with
        | None -> ""
        | Some selected ->
            match selected.Content with
            | Some content -> content
            | None -> selected.Description |> Option.defaultValue ""
        |> fun content -> content.Replace("<a ", "<a onclick='OpenLink()' ")

    let isAbsoluteHttpUrl (value: string) =
        if String.IsNullOrWhiteSpace value then
            false
        else
            match Uri.TryCreate(value, UriKind.Absolute) with
            | true, uri -> uri.Scheme = Uri.UriSchemeHttp || uri.Scheme = Uri.UriSchemeHttps
            | false, _ -> false

    let getChannelIdRoute =
        function
        | AllUnread -> "/channel/all"
        | ReadLater -> "/channel/readlater"
        | Starred -> "/channel/starred"
        | RecentlyRead -> "/channel/recentlyread"
        | ByGroupId groupId -> $"/group/{groupId}"
        | ByChannelId channelId -> $"/channel/{channelId}"
        | ByCategoryId categoryId -> $"/category/{categoryId}"
        | BySearchString text -> $"/search/{text}"

    let getFolderGroupId =
        function
        | SelectedGroup group -> if group.Id = 0 then None else Some group.Id
        | NotSelectedGroup -> None

    let getSelectedItem (items: ChannelItem list) =
        match items with
        | [] -> NotSelected
        | first :: _ -> Selected first

    let getPageTitle
        (id: ChannelId)
        (allTitle: string)
        (readLaterTitle: string)
        (favoritesTitle: string)
        (recentlyReadTitle: string)
        (searchTitle: string)
        (groupTitle: string option)
        (channelTitle: string option)
        (categoryTitle: string option)
        =
        match id with
        | AllUnread -> allTitle
        | ReadLater -> readLaterTitle
        | Starred -> favoritesTitle
        | RecentlyRead -> recentlyReadTitle
        | BySearchString _ -> searchTitle
        | ByGroupId _ -> groupTitle |> Option.defaultValue allTitle
        | ByChannelId _ -> channelTitle |> Option.defaultValue allTitle
        | ByCategoryId _ -> categoryTitle |> Option.defaultValue allTitle

    let getCountFromReaders
        (id: ChannelId)
        (allUnreadCount: unit -> int)
        (readLaterCount: unit -> int)
        (favoriteCount: unit -> int)
        (recentlyReadCount: unit -> int)
        (groupCount: int -> int)
        (channelCount: int -> int)
        (categoryCount: int -> int)
        (searchCount: string -> int)
        =
        match id with
        | AllUnread -> allUnreadCount ()
        | ReadLater -> readLaterCount ()
        | Starred -> favoriteCount ()
        | RecentlyRead -> recentlyReadCount ()
        | ByGroupId id -> groupCount id
        | ByChannelId id -> channelCount id
        | ByCategoryId id -> categoryCount id
        | BySearchString text -> searchCount text

    let getActionState (item: ChannelItem) =
        {
            IsRead = item.IsRead
            IsReadLater = item.IsReadLater
            IsFavorite = item.IsFavorite
            IsDeleted = item.IsDeleted
        }

    let setRead (item: ChannelItem) (isRead: bool) =
        item.IsRead <- isRead
        { getActionState item with IsRead = isRead }

    let setReadLater (item: ChannelItem) (isReadLater: bool) =
        item.IsReadLater <- isReadLater
        { getActionState item with IsReadLater = isReadLater }

    let setFavorite (item: ChannelItem) (isFavorite: bool) =
        item.IsFavorite <- isFavorite
        { getActionState item with IsFavorite = isFavorite }

    let deleteItem (item: ChannelItem) =
        item.IsDeleted <- true
        item.IsRead <- true
        { getActionState item with IsDeleted = true; IsRead = true }

    let getContentPageIcon
        (id: ChannelId)
        (channel: int -> Channel option)
        =
        match id with
        | AllUnread -> AllUnreadIcon
        | ReadLater -> ReadLaterIcon
        | Starred -> StarredIcon
        | RecentlyRead -> RecentlyReadIcon
        | ByChannelId id -> ChannelIcon(channel id)
        | ByGroupId _ -> GroupIcon
        | ByCategoryId _ -> CategoryIcon
        | BySearchString _ -> SearchIcon

    let getViewModel
        (title: string)
        (count: int)
        (feedItems: FeedViewer.Application.Types.FeedItemsState)
        (selectedItem: SelectedChannelItem)
        (isSynchronizing: bool)
        =
        {
            Title = title
            Count = count
            FeedItems = feedItems
            SelectedItem = selectedItem
            IsSynchronizing = isSynchronizing
        }

type ChannelItemActionHandler(channelItems: FeedViewer.Data.DataAccess.IChannelItems) =
    let logIfError (operation: string) (res: Result<unit, exn>) =
        match res with
        | Ok() -> ()
        | Error ex -> Debug.WriteLine $"Database error during {operation}: {ex}"

    interface FeedViewer.Application.Types.IChannelItemActionHandler with
        member this.SetRead(item, isRead) =
            let state = PageUtilities.setRead item isRead
            channelItems.SetRead(item.Id, isRead) |> logIfError $"SetRead({item.Id}, {isRead})"
            state

        member this.SetReadLater(item, isReadLater) =
            let state = PageUtilities.setReadLater item isReadLater
            channelItems.SetReadLater(item.Id, isReadLater) |> logIfError $"SetReadLater({item.Id}, {isReadLater})"
            state

        member this.SetFavorite(item, isFavorite) =
            let state = PageUtilities.setFavorite item isFavorite
            channelItems.SetFavorite(item.Id, isFavorite) |> logIfError $"SetFavorite({item.Id}, {isFavorite})"
            state

        member this.Delete(item) =
            let state = PageUtilities.deleteItem item
            channelItems.SetDeleted(item.Id, true) |> logIfError $"SetDeleted({item.Id}, true)"
            state

        member this.MarkAllRead(id) =
            match id with
            | FeedViewer.Application.Types.ByChannelId channelId ->
                channelItems.SetReadByChannelId(channelId, true)
                |> logIfError $"SetReadByChannelId({channelId}, true)"
            | FeedViewer.Application.Types.ByGroupId groupId ->
                channelItems.SetReadByGroupId(groupId, true)
                |> logIfError $"SetReadByGroupId({groupId}, true)"
            | FeedViewer.Application.Types.AllUnread ->
                channelItems.SetReadAll true
                |> logIfError "SetReadAll(true)"
            | _ -> ()
