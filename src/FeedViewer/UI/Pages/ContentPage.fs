namespace FeedViewer.UI.Pages

module ContentPage =
    open System.Linq
    open System.Threading.Tasks
    open Microsoft.FluentUI.AspNetCore.Components
    open Microsoft.JSInterop
    open Fun.Blazor
    open FeedViewer.Domain.Models
    open FeedViewer.Data.DataAccess
    open FeedViewer.Infrastructure.Services
    open FeedViewer.Application.Types
    open FeedViewer.Application
    open FeedViewer.UI.Components

    let load (id: ChannelId, isInitial: bool, store: IShareStore, channelItems: IChannelItems) =
        let offset =
            match store.FeedItems.Value with
            | LoadedFeedItemsList items -> PageUtilities.getFeedOffset (isInitial, Some items)
            | NotLoadedFeedItemsList -> PageUtilities.getFeedOffset (isInitial, None)

        let limit = store.Limit.Value

        let newItems =
            match id with
            | AllUnread -> channelItems.GetByRead(false, offset, limit)
            | ReadLater -> channelItems.GetByReadLater(true, offset, limit)
            | Starred -> channelItems.GetByFavorite(true, offset, limit)
            | RecentlyRead -> channelItems.GetByRead(true, offset, limit)
            | ByGroupId groupId -> channelItems.GetByGroupId(groupId, offset, limit)
            | ByChannelId channelId -> channelItems.GetByChannelId(channelId, offset, limit)
            | ByCategoryId categoryId -> channelItems.GetByCategoryId(categoryId, offset, limit)
            | BySearchString searchString -> channelItems.GetBySearchString(searchString, offset, limit)

        if isInitial then
            store.FeedItems.Publish(LoadedFeedItemsList newItems)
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

    let openChannelLink (id: ChannelId, dataAccess: IDataAccess, linkOpeningService: ILinkOpeningService) =
        match id with
        | ByChannelId channelId ->
            match dataAccess.Channels.Get channelId with
            | Some channel ->
                let url = channel.Link |> Option.defaultValue channel.Url
                linkOpeningService.OpenUrl url |> ignore
            | _ -> ignore ()
        | _ -> ignore ()

    let getCount (id: ChannelId, dataAccess: IDataAccess) =
        PageUtilities.getCountFromReaders
            id
            (fun () -> dataAccess.Channels.GetAllCount false)
            (fun () -> dataAccess.Channels.GetReadLaterCount())
            (fun () -> dataAccess.Channels.GetStarredCount())
            (fun () -> dataAccess.Channels.GetAllCount true)
            dataAccess.ChannelsGroups.GetGroupUnreadCount
            dataAccess.Channels.GetChannelUnreadCount
            dataAccess.Categories.GetByCategoryCount
            dataAccess.Channels.GetSearchCount

    let getTitle (id: ChannelId) (dataAccess: IDataAccess) (services: IServices) =
        let allTitle = string (services.Localizer["All"])

        let groupTitle =
            match id with
            | ByGroupId groupId ->
                dataAccess.ChannelsGroups.GetById groupId
                |> Option.map (fun group -> group.Name)
            | _ -> None

        let channelTitle =
            match id with
            | ByChannelId channelId -> dataAccess.Channels.Get channelId |> Option.map (fun channel -> channel.Title)
            | _ -> None

        let categoryTitle =
            match id with
            | ByCategoryId categoryId ->
                dataAccess.Categories.Get categoryId
                |> Option.map (fun category -> category.Name)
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
                 dataAccess: IDataAccess,
                 services: IServices,
                 jsRuntime: IJSRuntime,
                 actionHandler: IChannelItemActionHandler) ->
                store.CurrentChannelId.Publish id
                load (id, true, store, dataAccess.ChannelItems)

                match id with
                | BySearchString _ -> ()
                | _ ->
                    store.SearchString.Publish ""
                    store.SearchEnabled.Publish false

                match store.FeedItems.Value with
                | LoadedFeedItemsList items -> store.SelectedChannelItem.Publish(PageUtilities.getSelectedItem items)
                | NotLoadedFeedItemsList -> store.SelectedChannelItem.Publish NotSelected

                let title = getTitle id dataAccess services
                let count = getCount (id, dataAccess)
                store.CountItems.Publish count
                let viewModel = getViewModel title count store false
                store.ContentPageViewModel.Publish viewModel

                let loadItems channelId isInitial =
                    load (channelId, isInitial, store, dataAccess.ChannelItems)

                let synchronizeChannel channelId =
                    synchronize (channelId, services.ChannelReader)

                let openLink channelId =
                    openChannelLink (channelId, dataAccess, services.LinkOpeningService)

                FluentMultiSplitter'' {
                    Orientation Orientation.Horizontal
                    Width "100%"
                    Height "100%"

                    FluentMultiSplitterPane'' {
                        Size $"{store.LeftPaneWidth.Value}px"
                        Min "410px"

                        ContentPagePanels.feedListHeader
                            store
                            dataAccess
                            services
                            actionHandler
                            title
                            count
                            loadItems
                            synchronizeChannel
                            openLink

                        ContentPagePanels.feedItemsPane store dataAccess services (fun () ->
                            loadItems store.CurrentChannelId.Value false)
                    }

                    FluentMultiSplitterPane'' {
                        Min "410px"

                        ContentPagePanels.selectedItemHeader store dataAccess services actionHandler (fun channelId ->
                            getCount (channelId, dataAccess))

                        ContentPagePanels.selectedItemContent store jsRuntime
                    }
                })
