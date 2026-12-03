namespace FeedViewer.UI.Pages

module ContentPage =
    open System.Linq
    open System.Threading.Tasks
    open Microsoft.AspNetCore.Components.Web.Virtualization
    open Microsoft.FluentUI.AspNetCore.Components
    open Microsoft.JSInterop
    open FSharp.Data.Adaptive
    open Fun.Blazor
    open FeedViewer.Domain.Models
    open FeedViewer.Data.DataAccess
    open FeedViewer.Infrastructure.Services
    open FeedViewer.Application.Types
    open FeedViewer.Application
    open FeedViewer.UI.Components
    open FeedViewer.UI.Components.UiComponents

    let load (id: ChannelId, isInitial: bool, store: IShareStore, channelItems: IChannelItems) =
        let offset =
            match store.FeedItems.Value with
            | LoadedFeedItemsList items ->
                PageUtilities.getFeedOffset(isInitial, Some items)
            | NotLoadedFeedItemsList ->
                PageUtilities.getFeedOffset(isInitial, None)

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
            | LoadedFeedItemsList items ->
                store.FeedItems.Publish(PageUtilities.appendFeedItems false items newItems)
            | NotLoadedFeedItemsList ->
                store.FeedItems.Publish(PageUtilities.appendFeedItems false [] newItems)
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
                let url =
                    match channel.Link with
                    | Some link -> link
                    | None -> channel.Url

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

    let getTitle
        (id: ChannelId)
        (dataAccess: IDataAccess)
        (services: IServices)
        =
        let allTitle = string (services.Localizer["All"])

        let groupTitle =
            match id with
            | ByGroupId groupId ->
                dataAccess.ChannelsGroups.GetById groupId
                |> Option.map (fun group -> group.Name)
            | _ -> None

        let channelTitle =
            match id with
            | ByChannelId channelId ->
                dataAccess.Channels.Get channelId
                |> Option.map (fun channel -> channel.Title)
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

    let getViewModel
        (title: string)
        (count: int)
        (store: IShareStore)
        (isSynchronizing: bool)
        =
        let feedItems =
            match store.FeedItems.Value with
            | LoadedFeedItemsList items -> LoadedFeedItemsList items
            | NotLoadedFeedItemsList -> NotLoadedFeedItemsList

        PageUtilities.getViewModel title count feedItems store.SelectedChannelItem.Value isSynchronizing

    let createContentPage (id: ChannelId) =
        html.inject (fun (store: IShareStore, dataAccess: IDataAccess, services: IServices, jsRuntime: IJSRuntime, actionHandler: IChannelItemActionHandler) ->
            store.CurrentChannelId.Publish id
            load (id, true, store, dataAccess.ChannelItems)

            match id with
            | BySearchString _ -> ()
            | _ ->
                store.SearchString.Publish ""
                store.SearchEnabled.Publish false

            match store.FeedItems.Value with
            | LoadedFeedItemsList items ->
                store.SelectedChannelItem.Publish(PageUtilities.getSelectedItem items)
            | NotLoadedFeedItemsList -> store.SelectedChannelItem.Publish NotSelected

            let title = getTitle id dataAccess services
            let count = getCount (id, dataAccess)
            store.CountItems.Publish count
            let viewModel = getViewModel title count store false
            store.ContentPageViewModel.Publish viewModel

            fragment {
                FluentStack'' {
                    style' "height: 80px;margin-top: 5px"
                    Orientation Orientation.Horizontal

                    adapt {
                        let! leftPaneWidth, setLeftPaneWidth = store.LeftPaneWidth.WithSetter()
                        let! countItems, setCountItems = store.CountItems.WithSetter()
                        let! searchString, setSearchString = store.SearchString.WithSetter()
                        let! synchronizeButtonDisabled, setSynchronizeButtonDisabled = cval(false).WithSetter()
                        let! searchEnabled, setSearchEnabled = store.SearchEnabled.WithSetter()
                        let h4width = leftPaneWidth - 30

                        let cursorStyle =
                            match store.CurrentChannelId.Value with
                            | ByChannelId _ -> "cursor: pointer"
                            | _ -> ""

                        let getIcon: Icon =
                            match store.CurrentChannelId.Value with
                            | AllUnread -> Icons.Regular.Size20.Document()
                            | ReadLater -> Icons.Regular.Size20.Flag()
                            | Starred -> Icons.Regular.Size20.Star()
                            | RecentlyRead -> Icons.Regular.Size20.Clock()
                            | ByChannelId channelId -> dataAccess.Channels.Get channelId |> Navmenu.getChannelIcon20
                            | ByGroupId _ -> Icons.Regular.Size20.Folder()
                            | ByCategoryId _ -> Icons.Regular.Size20.Bookmark()
                            | BySearchString _ -> Icons.Regular.Size20.Search()

                        let searchStringChanged (str: string) =
                            setSearchString str
                            setSearchEnabled (PageUtilities.getSearchEnabled str)

                        FluentStack'' {
                            Orientation Orientation.Vertical
                            width $"{leftPaneWidth}px;"

                            FluentStack'' {
                                Orientation Orientation.Horizontal

                                FluentIcon'' { value getIcon }

                                FluentLabel'' {
                                    Typo Typography.H5
                                    Color Color.Accent

                                    style'
                                        $"width:{h4width}px;{cursorStyle};white-space: nowrap;overflow: hidden;text-overflow: ellipsis;font-weight: bold;"

                                    onclick (fun _ ->
                                        openChannelLink (
                                            store.CurrentChannelId.Value,
                                            dataAccess,
                                            services.LinkOpeningService
                                        ))

                                    $"{viewModel.Title} ({viewModel.Count})"
                                }
                            }

                            FluentStack'' {
                                Orientation Orientation.Horizontal
                                HorizontalGap 2

                                FluentTextField'' {
                                    placeholder (string (services.Localizer["Search"]))
                                    style' "min-width: 150px;width: 100%;"
                                    minlength 3
                                    maxlength 35

                                    onkeydown (fun e ->
                                        if e.Key = "Enter" && searchEnabled then
                                            services.Navigation.NavigateTo $"/search/{searchString}")

                                    Immediate true
                                    Value searchString
                                    ValueChanged(fun s -> searchStringChanged s)
                                }

                                FluentButton'' {
                                    IconStart(Icons.Regular.Size20.Search())
                                    disabled (not searchEnabled)
                                    Title(string (services.Localizer["Search"]))
                                    OnClick(fun _ -> services.Navigation.NavigateTo $"/search/{searchString}")
                                }

                                FluentButton'' {
                                    IconStart(Icons.Regular.Size20.CheckmarkCircle())
                                    Title(string (services.Localizer["MarkAllRead"]))

                                    OnClick(fun _ ->
                                        actionHandler.MarkAllRead store.CurrentChannelId.Value
                                        load (store.CurrentChannelId.Value, true, store, dataAccess.ChannelItems))
                                }

                                FluentButton'' {
                                    IconStart(Icons.Regular.Size20.ArrowSyncCircle())
                                    Title(string (services.Localizer["Synchronize"]))
                                    disabled synchronizeButtonDisabled

                                    OnClick(fun _ ->
                                        task {
                                            setSynchronizeButtonDisabled true

                                            let! chnls = synchronize (store.CurrentChannelId.Value, services.ChannelReader)

                                            load (store.CurrentChannelId.Value, false, store, dataAccess.ChannelItems)

                                            setSynchronizeButtonDisabled false
                                        })
                                }
                            }
                        }
                    }

                    adapt {
                        let! feedItems, setFeedItems = store.FeedItems.WithSetter()
                        let! selectedItem, setSelectedItem = store.SelectedChannelItem.WithSetter()
                        let! leftPaneWidth, setLeftPaneWidth = store.LeftPaneWidth.WithSetter()
                        let! currentChannelId, setCurrentChannelId = store.CurrentChannelId.WithSetter()

                        div {
                            style' ("width: calc(100% - " + leftPaneWidth.ToString() + "px);overflow: hidden;")

                            match selectedItem with
                            | NotSelected -> ()
                            | Selected selItem ->
                                let link =
                                    match selItem.Link with
                                    | Some link -> link
                                    | None -> "#"

                                let channel = dataAccess.Channels.Get selItem.ChannelId

                                let setRead (chItem: ChannelItem, read: bool) =
                                    let state = actionHandler.SetRead(chItem, read)
                                    store.CurrentIsRead.Publish state.IsRead
                                    store.CountItems.Publish(getCount (currentChannelId, dataAccess))
                                    setSelectedItem (Selected chItem)

                                setRead (selItem, true)
                                store.CurrentIsReadLater.Publish selItem.IsReadLater
                                store.CurrentIsFavorite.Publish selItem.IsFavorite

                                a {
                                    class' "channel-item-title"
                                    style' "font-size: 18px;"
                                    title' selItem.Title
                                    href link
                                    onclick "OpenLink()"
                                    selItem.Title
                                }

                                FluentStack'' {
                                    FluentIcon'' { value (Navmenu.getChannelIcon20 channel) }

                                    match channel with
                                    | None -> ""
                                    | Some channel ->
                                        span {
                                            class' "channel-name"
                                            style' "width: 100%;"

                                            FluentAnchor'' {
                                                Appearance Appearance.Hypertext
                                                style' "font-size: 16px;"
                                                class' "channel-name"
                                                href "#"

                                                title' (
                                                    match channel.Description with
                                                    | Some description -> description
                                                    | None -> channel.Title
                                                )

                                                OnClick(fun _ ->
                                                    match channel.Link with
                                                    | None -> services.LinkOpeningService.OpenUrl channel.Url
                                                    | Some link -> services.LinkOpeningService.OpenUrl link)

                                                channel.Title
                                            }
                                        }

                                    match selItem.PublishingDate with
                                    | Some date ->
                                        span {
                                            style'
                                                "font-style: italic;font-size: 12px;white-space: nowrap;margin-right: 40px;"

                                            date.ToLongDateString()
                                        }
                                    | None -> ""
                                }

                                FluentStack'' {
                                    Orientation Orientation.Horizontal
                                    HorizontalGap 2

                                    createToggleIconButton (
                                        selItem.IsRead
                                    ) (string (services.Localizer["SetAsRead"])) (Icons.Filled.Size16.CheckboxChecked()) (Icons.Regular.Size16.CheckboxUnchecked()) (fun b -> setRead (selItem, b))

                                    createToggleIconButton (
                                        selItem.IsReadLater
                                    ) (string (services.Localizer["SetReadLater"])) (Icons.Filled.Size16.Flag()) (Icons.Regular.Size16.Flag()) (fun b ->
                                            let state = actionHandler.SetReadLater(selItem, b)
                                            store.CurrentIsReadLater.Publish state.IsReadLater
                                            setSelectedItem (Selected selItem))

                                    createToggleIconButton (
                                        selItem.IsFavorite
                                    ) (string (services.Localizer["SetFavorite"])) (Icons.Filled.Size16.Star()) (Icons.Regular.Size16.Star()) (fun b ->
                                            let state = actionHandler.SetFavorite(selItem, b)
                                            store.CurrentIsFavorite.Publish state.IsFavorite
                                            setSelectedItem (Selected selItem))

                                    FluentButton'' {
                                        IconStart(Icons.Regular.Size16.Delete())
                                        style' "height: 20px;"
                                        title' (string (services.Localizer["Delete"]))

                                        OnClick(fun _ ->
                                            actionHandler.Delete selItem |> ignore

                                            let items =
                                                match feedItems with
                                                | NotLoadedFeedItemsList -> []
                                                | LoadedFeedItemsList lst -> lst

                                            let updatedItems =
                                                items
                                                |> List.filter ((<>) selItem)

                                            setFeedItems (LoadedFeedItemsList updatedItems)

                                            match PageUtilities.getItemAfterDelete items selItem with
                                            | Some nextItem -> setSelectedItem (Selected nextItem)
                                            | None -> setSelectedItem NotSelected

                                        )
                                    }

                                    FluentButton'' {
                                        IconStart(Icons.Regular.Size16.Bookmark())
                                        style' "height: 20px;"
                                        title' (string (services.Localizer["Categories"]))

                                        OnClick(fun _ ->
                                            task {
                                                let data = dataAccess.Categories.GetByChannelItemId selItem.Id

                                                let parameters = DialogParameters<list<Category>>()
                                                parameters.Content <- data
                                                parameters.Title <- string (services.Localizer["Categories"])
                                                parameters.Alignment <- HorizontalAlignment.Right
                                                parameters.Width <- "260px"
                                                parameters.Modal <- true
                                                parameters.PrimaryAction <- null
                                                parameters.SecondaryAction <- null

                                                let! dialog =
                                                    services.DialogService.ShowPanelAsync<CategoriesPanel>(
                                                        data,
                                                        parameters
                                                    )
                                                    |> Async.AwaitTask

                                                ()
                                            })
                                    }
                                }
                        }
                    }
                }

                FluentSplitter'' {
                    Orientation Orientation.Horizontal
                    Panel1MinSize "200px"
                    Panel1Size "350px"
                    Panel2MinSize "200px"
                    style' "height: calc(100% - 85px);"

                    OnResized(fun args -> store.LeftPaneWidth.Publish args.Panel1Size)

                    Panel1(
                        div {
                            adapt {
                                let! feedItems, setFeedItems = store.FeedItems.WithSetter()
                                let! currentIsRead, setCurrentIsRead = store.CurrentIsRead.WithSetter()

                                let! currentIsReadLater, setCurrentIsReadLater = store.CurrentIsReadLater.WithSetter()

                                let! currentIsFavorite, setCurrentIsFavorite = store.CurrentIsFavorite.WithSetter()

                                let items =
                                    match feedItems with
                                    | NotLoadedFeedItemsList -> []
                                    | LoadedFeedItemsList lst -> lst

                                let! selectedItem, setSelectedItem = store.SelectedChannelItem.WithSetter()

                                let channel (curr: ChannelItem) = dataAccess.Channels.Get curr.ChannelId

                                let channelName (curr: ChannelItem) =
                                    match channel curr with
                                    | Some c -> c.Title
                                    | None -> ""

                                let isCurrent (curr: ChannelItem) =
                                    match selectedItem with
                                    | NotSelected -> false
                                    | Selected item -> curr.Id = item.Id

                                let isLastItem (curr: ChannelItem) =
                                    match items |> List.tryLast with
                                    | Some last -> curr.Id = last.Id
                                    | None -> false

                                let addNextItems (curr: ChannelItem) =
                                    if isLastItem curr && items.Length < store.CountItems.Value then
                                        load (store.CurrentChannelId.Value, false, store, dataAccess.ChannelItems)

                                let getSelectedClass (curr: ChannelItem) =
                                    if isCurrent curr then
                                        "channel-item selected-channel-item"
                                    else
                                        "channel-item"

                                let getIsCheckedIcon (item: ChannelItem) : Icon =
                                    let isRead = if isCurrent item then currentIsRead else item.IsRead

                                    if isRead then
                                        Icons.Filled.Size16.CheckboxChecked()
                                    else
                                        Icons.Filled.Size16.CheckboxUnchecked()

                                let getIsReadLaterIcon (item: ChannelItem) : Icon =
                                    let isReadLater =
                                        if isCurrent item then
                                            currentIsReadLater
                                        else
                                            item.IsReadLater

                                    if isReadLater then
                                        Icons.Filled.Size16.Flag()
                                    else
                                        Icons.Regular.Size16.Flag()

                                let getIsFavoriteIcon (item: ChannelItem) : Icon =
                                    let isFavorite =
                                        if isCurrent item then
                                            currentIsFavorite
                                        else
                                            item.IsFavorite

                                    if isFavorite then
                                        Icons.Filled.Size16.Star()
                                    else
                                        Icons.Regular.Size16.Star()

                                Virtualize'' {
                                    Items(items.ToList<ChannelItem>())

                                    ItemContent(fun item ->
                                        addNextItems item

                                        div {
                                            class' (getSelectedClass item)

                                            style'
                                                $"""color: var(--neutral-foreground-{if item.IsRead then "hover" else "rest"});"""

                                            onclick (fun _ -> setSelectedItem (Selected item))

                                            div {
                                                class' "channel-item-title"
                                                title' item.Title
                                                item.Title
                                            }

                                            FluentStack'' {
                                                Orientation Orientation.Horizontal
                                                HorizontalGap 2

                                                FluentIcon'' {
                                                    value (Navmenu.getChannelIcon (channel item, IconSize.Size16))
                                                }

                                                span {
                                                    class' "channel-name"

                                                    channelName item
                                                }

                                                FluentSpacer''

                                                match item.PublishingDate with
                                                | Some date ->
                                                    span {
                                                        style' "font-style: italic;font-size: 12px;"
                                                        date.ToShortDateString()
                                                    }
                                                | None -> ""

                                                FluentIcon'' { Value(getIsCheckedIcon item) }
                                                FluentIcon'' { Value(getIsReadLaterIcon item) }
                                                FluentIcon'' { Value(getIsFavoriteIcon item) }
                                            }

                                            div {
                                                class' "channel-item-description"

                                                match item.ThumbnailUrl with
                                                | Some url ->
                                                    img {
                                                        src url
                                                        loadingExperimental true
                                                    }
                                                | None -> ()

                                                item.DescriptionText()
                                            }
                                        })

                                    EmptyContent(
                                        div {
                                            style' "font-size: 12px; font-weight: bold;"
                                            string (services.Localizer["NoItems"])
                                        }
                                    )
                                }
                            }
                        }
                    )

                    Panel2(
                        div {
                            class' "channel-item-content"

                            adapt {
                                let! selectedItem, setSelectedItem = store.SelectedChannelItem.WithSetter()
                                let navLogic = NextPreviousNavigation(store, jsRuntime)

                                let contentHtml =
                                    match selectedItem with
                                    | NotSelected -> PageUtilities.getItemContent None
                                    | Selected item -> PageUtilities.getItemContent (Some item)

                                FluentCard'' {
                                    id "contentCard"
                                    style' "height: 100%;overflow: auto;"

                                    FluentFlipper'' {
                                        style' "position: absolute; top: 50%;left:10px;"
                                        Direction FlipperDirection.Previous
                                        disabled navLogic.IsPreviousDisabled

                                        onclick (fun _ -> navLogic.MoveToPrevious)
                                    }

                                    FluentFlipper'' {
                                        style' "position: absolute; top: 50%;right:10px;"
                                        Direction FlipperDirection.Next
                                        disabled navLogic.IsNextDisabled
                                        onclick (fun _ -> navLogic.MoveToNext)
                                    }

                                    div {
                                        style' "height: 100%;overflow: auto;padding: 0 10px 0 15px;margin-right: 15px;"

                                        childContentRaw contentHtml
                                    }
                                }
                            }
                        }
                    )
                }
            })
