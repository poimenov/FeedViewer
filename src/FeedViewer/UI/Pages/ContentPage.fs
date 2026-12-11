namespace FeedViewer.UI.Pages

module ContentPage =
    open System.Linq
    open System.Threading.Tasks
    open Microsoft.FluentUI.AspNetCore.Components
    open Microsoft.Extensions.Logging
    open Microsoft.JSInterop
    open Fun.Blazor
    open FeedViewer.Domain.Models
    open FeedViewer.Data.DataAccess
    open FeedViewer.Infrastructure.Services
    open FeedViewer.Application.Types
    open FeedViewer.Application
    open FeedViewer.UI.Components
    open System

    let load
        (
            id: ChannelId,
            isInitial: bool,
            store: IShareStore,
            channelItems: IChannelItems,
            showError: exn * string -> unit
        ) =
        let offset =
            match store.FeedItems.Value with
            | LoadedFeedItemsList items -> PageUtilities.getFeedOffset (isInitial, Some items)
            | NotLoadedFeedItemsList -> PageUtilities.getFeedOffset (isInitial, None)

        let limit = store.Limit.Value

        let itemsResult =
            match id with
            | AllUnread -> channelItems.GetByRead(false, offset, limit)
            | ReadLater -> channelItems.GetByReadLater(true, offset, limit)
            | Starred -> channelItems.GetByFavorite(true, offset, limit)
            | RecentlyRead -> channelItems.GetByRead(true, offset, limit)
            | ByGroupId groupId -> channelItems.GetByGroupId(groupId, offset, limit)
            | ByChannelId channelId -> channelItems.GetByChannelId(channelId, offset, limit)
            | ByCategoryId categoryId -> channelItems.GetByCategoryId(categoryId, offset, limit)
            | BySearchString searchString -> channelItems.GetBySearchString(searchString, offset, limit)

        let newItems =
            match itemsResult with
            | Ok items -> items
            | Error ex ->
                showError (ex, $"Database error loading items for {id}")
                []

        if isInitial then
            match store.SelectedChannelItem.Value with
            | NotSelected -> store.FeedItems.Publish(LoadedFeedItemsList newItems)
            | Selected x ->
                match store.CurrentChannelId.Value with
                | AllUnread -> store.FeedItems.Publish(LoadedFeedItemsList([ x ] @ newItems))
                | ByChannelId channelId ->
                    if x.ChannelId = channelId then
                        store.FeedItems.Publish(LoadedFeedItemsList([ x ] @ newItems))
                    else
                        store.FeedItems.Publish(LoadedFeedItemsList newItems)
                | _ -> store.FeedItems.Publish(LoadedFeedItemsList newItems)
        elif newItems.Count() > 0 then
            match store.FeedItems.Value with
            | LoadedFeedItemsList items -> store.FeedItems.Publish(PageUtilities.appendFeedItems false items newItems)
            | NotLoadedFeedItemsList -> store.FeedItems.Publish(PageUtilities.appendFeedItems false [] newItems)
        else
            ()

    let synchronize (id: ChannelId, reader: IChannelReader) : Task<Channel array> =
        match id with
        | AllUnread -> reader.ReadAllChannelsAsync() |> Async.StartAsTask
        | ByGroupId groupId -> reader.ReadGroupAsync groupId |> Async.StartAsTask
        | ByChannelId channelId ->
            let readChannel (id: int) = reader.ReadChannelAsync id
            [ channelId ] |> List.map readChannel |> Async.Parallel |> Async.StartAsTask
        | RecentlyRead -> Task.FromResult [||]
        | ByCategoryId _ -> Task.FromResult [||]
        | BySearchString _ -> Task.FromResult [||]
        | ReadLater -> Task.FromResult [||]
        | Starred -> Task.FromResult [||]

    let openChannelLink (id: ChannelId, services: IServices, showError: exn * string -> unit) =
        match id with
        | ByChannelId channelId ->
            match services.DataAccess.Channels.Get channelId with
            | Ok(Some channel) ->
                let url = channel.Link |> Option.defaultValue channel.Url
                services.LinkOpeningService.OpenUrl url |> ignore
            | Ok None -> ()
            | Error ex -> showError (ex, $"Database error getting channel Id={channelId} to open link")
        | _ -> ()

    let getCount (id: ChannelId, dataAccess: IDataAccess, showError: exn * string -> unit) =
        let unwrap (opName: string) (res: Result<int, exn>) =
            match res with
            | Ok v -> v
            | Error ex ->
                showError (ex, $"Database error during {opName}")
                0

        PageUtilities.getCountFromReaders
            id
            (fun () -> dataAccess.Channels.GetAllCount false |> unwrap "GetAllCount(false)")
            (fun () -> dataAccess.Channels.GetReadLaterCount() |> unwrap "GetReadLaterCount")
            (fun () -> dataAccess.Channels.GetStarredCount() |> unwrap "GetStarredCount")
            (fun () -> dataAccess.Channels.GetAllCount true |> unwrap "GetAllCount(true)")
            (fun groupId ->
                dataAccess.ChannelsGroups.GetGroupUnreadCount groupId
                |> unwrap $"GetGroupUnreadCount({groupId})")
            (fun channelId ->
                dataAccess.Channels.GetChannelUnreadCount channelId
                |> unwrap $"GetChannelUnreadCount({channelId})")
            (fun categoryId ->
                dataAccess.Categories.GetByCategoryCount categoryId
                |> unwrap $"GetByCategoryCount({categoryId})")
            (fun search -> dataAccess.Channels.GetSearchCount search |> unwrap $"GetSearchCount({search})")

    let getTitle (id: ChannelId) (services: IServices) (showError: exn * string -> unit) =
        let allTitle = string (services.Localizer["All"])

        let groupTitle =
            match id with
            | ByGroupId groupId ->
                match services.DataAccess.ChannelsGroups.GetById groupId with
                | Ok groupOpt -> groupOpt |> Option.map (fun group -> group.Name)
                | Error ex ->
                    showError (ex, $"Database error getting group title for Id={groupId}")
                    None
            | _ -> None

        let channelTitle =
            match id with
            | ByChannelId channelId ->
                match services.DataAccess.Channels.Get channelId with
                | Ok channelOpt -> channelOpt |> Option.map (fun channel -> channel.Title)
                | Error ex ->
                    showError (ex, $"Database error getting channel title for Id={channelId}")
                    None
            | _ -> None

        let categoryTitle =
            match id with
            | ByCategoryId categoryId ->
                match services.DataAccess.Categories.Get categoryId with
                | Ok categoryOpt -> categoryOpt |> Option.map (fun category -> category.Name)
                | Error ex ->
                    showError (ex, $"Database error getting category title for Id={categoryId}")
                    None
            | _ -> None

        PageUtilities.getPageTitle
            id
            allTitle
            (string (services.Localizer["ReadLater"]))
            (string (services.Localizer["Favorites"]))
            (string (services.Localizer["RecentlyRead"]))
            (string (services.Localizer["SearchResults"]))
            groupTitle
            channelTitle
            categoryTitle

    let getViewModel (title: string) (count: int) (store: IShareStore) (isSynchronizing: bool) =
        let feedItems =
            match store.FeedItems.Value with
            | LoadedFeedItemsList items -> LoadedFeedItemsList items
            | NotLoadedFeedItemsList -> NotLoadedFeedItemsList

        PageUtilities.getViewModel title count feedItems store.SelectedChannelItem.Value isSynchronizing

    let createContentPage (id: ChannelId) =
        html.inject
            (fun
                (store: IShareStore,
                 hook: IComponentHook,
                 services: IServices,
                 jsRuntime: IJSRuntime,
                 logger: ILogger<IServices>) ->

                let showError (ex: exn, message: string) =
                    logger.LogError(ex, message)

                    services.NotificationService.ShowErrorToastAsync("Error", ex.Message, Nullable<int>(), null, null)
                    |> ignore

                hook.AddInitializedTask(fun () ->
                    task {
                        if store.IsFirstLoading.Value && store.IsLoading.Value = false then
                            store.IsLoading.Publish true
                            let sw = Diagnostics.Stopwatch.StartNew()

                            Async.StartWithContinuations(
                                services.ChannelReader.ReadAllChannelsAsync(),
                                (fun _ ->
                                    load (
                                        store.CurrentChannelId.Value,
                                        true,
                                        store,
                                        services.DataAccess.ChannelItems,
                                        showError
                                    )

                                    logger.LogInformation(sprintf "Loading time: %d s" sw.Elapsed.Seconds)
                                    store.IsFirstLoading.Publish false
                                    store.IsLoading.Publish false),
                                (fun ex ->
                                    showError (ex, "Error reading all channels on navigation initialization")
                                    store.IsLoading.Publish false),
                                (fun _ -> ())
                            )
                        else
                            ()
                    })

                store.CurrentChannelId.Publish id
                load (id, true, store, services.DataAccess.ChannelItems, showError)

                match id with
                | BySearchString _ -> ()
                | _ ->
                    store.SearchString.Publish ""
                    store.SearchEnabled.Publish false

                match store.FeedItems.Value with
                | LoadedFeedItemsList items -> store.SelectedChannelItem.Publish(PageUtilities.getSelectedItem items)
                | NotLoadedFeedItemsList -> store.SelectedChannelItem.Publish NotSelected

                let title = getTitle id services showError
                let count = getCount (id, services.DataAccess, showError)
                store.CountItems.Publish count
                let viewModel = getViewModel title count store false
                store.ContentPageViewModel.Publish viewModel

                let loadItems channelId isInitial =
                    load (channelId, isInitial, store, services.DataAccess.ChannelItems, showError)

                let synchronizeChannel channelId =
                    synchronize (channelId, services.ChannelReader)

                let openLink channelId =
                    openChannelLink (channelId, services, showError)

                FluentMultiSplitter'' {
                    Orientation Orientation.Horizontal
                    Width "100%"
                    Height "100%"

                    FluentMultiSplitterPane'' {
                        Size $"{store.LeftPaneWidth.Value}px"
                        Min "420px"

                        ContentPagePanels.feedListHeader
                            store
                            services
                            logger
                            services.ActionHandler
                            title
                            count
                            loadItems
                            synchronizeChannel
                            openLink

                        ContentPagePanels.feedItemsPane store services logger (fun () ->
                            loadItems store.CurrentChannelId.Value false)
                    }

                    FluentMultiSplitterPane'' {
                        Min "400px"

                        ContentPagePanels.selectedItemHeader
                            store
                            services
                            logger
                            services.ActionHandler
                            (fun channelId -> getCount (channelId, services.DataAccess, showError))

                        ContentPagePanels.selectedItemContent store jsRuntime services.Localizer
                    }
                })
