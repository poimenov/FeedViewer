namespace FeedViewer.UI.Components

module ContentPagePanels =
    open System.Linq
    open Microsoft.AspNetCore.Components.Web.Virtualization
    open Microsoft.FluentUI.AspNetCore.Components
    open Microsoft.Extensions.Logging
    open Microsoft.JSInterop
    open Fun.Blazor
    open FeedViewer.Domain.Models
    open FeedViewer.Data.DataAccess
    open FeedViewer.Infrastructure.Services
    open FeedViewer.Application.Types
    open FeedViewer.Application
    open FeedViewer.UI.Components.UiComponents

    let private getChannelSafe (dataAccess: IDataAccess) (logger: ILogger) (channelId: int) : Channel option =
        match dataAccess.Channels.Get channelId with
        | Ok ch -> ch
        | Error ex ->
            logger.LogError(ex, "Database error getting channel Id={ChannelId}", channelId)
            None

    let feedListHeader
        (store: IShareStore)
        (services: IServices)
        (logger: ILogger)
        (actionHandler: IChannelItemActionHandler)
        (title: string)
        (count: int)
        (load: ChannelId -> bool -> unit)
        (synchronize: ChannelId -> System.Threading.Tasks.Task<Channel array>)
        (openChannelLink: ChannelId -> unit)
        =
        adapt {
            let! leftPaneWidth, _ = store.LeftPaneWidth.WithSetter()
            let! searchString, setSearchString = store.SearchString.WithSetter()
            let! isLoading, setIsLoading = store.IsLoading.WithSetter()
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
                | ByChannelId channelId ->
                    getChannelSafe services.DataAccess logger channelId |> Navmenu.getChannelIcon20
                | ByGroupId _ -> Icons.Regular.Size20.Folder()
                | ByCategoryId _ -> Icons.Regular.Size20.Bookmark()
                | BySearchString _ -> Icons.Regular.Size20.Search()

            let searchStringChanged (value: string) =
                setSearchString value
                setSearchEnabled (PageUtilities.getSearchEnabled value)

            FluentStack'' {
                style'
                    "height: 100px;min-height: 100px;flex-shrink: 0;margin-bottom: 8px;padding: 8px;box-sizing: border-box;overflow: hidden;"

                Orientation Orientation.Vertical
                VerticalGap "10px"
                width $"{leftPaneWidth}px"

                FluentStack'' {
                    Orientation Orientation.Horizontal
                    HorizontalGap "var(--spacingHorizontalS)"

                    FluentIcon'' {
                        value getIcon
                        style' "height: 20px;"
                    }

                    b {
                        style'
                            $"width:{h4width}px;{cursorStyle};white-space: nowrap;overflow: hidden;text-overflow: ellipsis;font-weight: bold;font-size: 18px;"

                        onclick (fun _ -> openChannelLink store.CurrentChannelId.Value)
                        $"{title} ({count})"
                    }
                }

                FluentProgressBar'' {
                    width "100%"
                    style' "height: 6px;"
                    Thickness ProgressThickness.Medium
                    Visible isLoading
                }

                FluentStack'' {
                    Orientation Orientation.Horizontal
                    VerticalAlignment VerticalAlignment.Center
                    HorizontalGap "2px"

                    FluentTextInput'' {
                        placeholder (string (services.Localizer["Search"]))
                        style' "min-width: 150px;width: 100%;"
                        minlength 3
                        maxlength 35

                        onkeydown (fun e ->
                            if e.Key = "Enter" && searchEnabled then
                                services.Navigation.NavigateTo $"/search/{searchString}")

                        immediate true
                        value searchString
                        valueChanged (fun s -> searchStringChanged s)
                    }

                    FluentButton'' {
                        Appearance ButtonAppearance.Transparent
                        IconStart(Icons.Regular.Size20.Search())
                        disabled (not searchEnabled)
                        Title(string (services.Localizer["Search"]))
                        OnClick(fun _ -> services.Navigation.NavigateTo $"/search/{searchString}")
                    }

                    FluentButton'' {
                        Appearance ButtonAppearance.Transparent
                        IconStart(Icons.Regular.Size20.CheckmarkCircle())
                        Title(string (services.Localizer["MarkAllRead"]))

                        OnClick(fun _ ->
                            actionHandler.MarkAllRead store.CurrentChannelId.Value
                            load store.CurrentChannelId.Value true)
                    }

                    FluentButton'' {
                        Appearance ButtonAppearance.Transparent
                        IconStart(Icons.Regular.Size20.ArrowSyncCircle())
                        Title(string (services.Localizer["Synchronize"]))
                        disabled isLoading

                        OnClick(fun _ ->
                            task {
                                setIsLoading true
                                let! _ = synchronize store.CurrentChannelId.Value
                                load store.CurrentChannelId.Value true
                                setIsLoading false
                            })
                    }
                }
            }
        }

    let selectedItemHeader
        (store: IShareStore)
        (services: IServices)
        (logger: ILogger)
        (actionHandler: IChannelItemActionHandler)
        (getCount: ChannelId -> int)
        =
        adapt {
            let! feedItems, setFeedItems = store.FeedItems.WithSetter()
            let! selectedItem, setSelectedItem = store.SelectedChannelItem.WithSetter()
            let! currentChannelId, _ = store.CurrentChannelId.WithSetter()

            div {
                style'
                    "height: 100px;min-height: 100px;flex-shrink: 0;margin-bottom: 8px;padding: 8px;box-sizing: border-box;overflow: hidden;"

                match selectedItem with
                | NotSelected -> ()
                | Selected item ->
                    let link = item.Link |> Option.defaultValue "#"
                    let channel = getChannelSafe services.DataAccess logger item.ChannelId

                    let setRead (channelItem: ChannelItem) =
                        let state = actionHandler.SetRead(channelItem, true)
                        store.CurrentIsRead.Publish state.IsRead
                        store.CountItems.Publish(getCount currentChannelId)
                        setSelectedItem (Selected channelItem)

                    setRead item
                    store.CurrentIsReadLater.Publish item.IsReadLater
                    store.CurrentIsFavorite.Publish item.IsFavorite

                    a {
                        class' "channel-item-title"
                        style' "font-size: 18px;"
                        title' item.Title
                        href link
                        onclick "OpenLink()"
                        item.Title
                    }

                    FluentStack'' {
                        Orientation Orientation.Horizontal
                        VerticalAlignment VerticalAlignment.Center
                        HorizontalGap "var(--spacingHorizontalS)"

                        FluentIcon'' {
                            value (Navmenu.getChannelIcon20 channel)
                            style' "height: 20px;"
                        }

                        match channel with
                        | None -> ""
                        | Some channel ->
                            span {
                                class' "channel-name"
                                style' "width: 100%;"

                                a {
                                    style' "font-size: 16px;"
                                    class' "channel-name"
                                    href "#"
                                    title' (channel.Description |> Option.defaultValue channel.Title)

                                    onclick (fun _ ->
                                        services.LinkOpeningService.OpenUrl(
                                            channel.Link |> Option.defaultValue channel.Url
                                        ))

                                    channel.Title
                                }
                            }

                        match item.PublishingDate with
                        | Some date ->
                            span {
                                style' "font-style: italic;font-size: 12px;white-space: nowrap;margin-right: 40px;"
                                date.ToLongDateString()
                            }
                        | None -> ""
                    }

                    FluentStack'' {
                        Orientation Orientation.Horizontal
                        VerticalAlignment VerticalAlignment.Center
                        HorizontalGap "2px"

                        createToggleIconButton
                            item.IsRead
                            (string (services.Localizer["SetAsRead"]))
                            (Icons.Filled.Size16.CheckboxChecked())
                            (Icons.Regular.Size16.CheckboxUnchecked())
                            (fun value ->
                                let state = actionHandler.SetRead(item, value)
                                store.CurrentIsRead.Publish state.IsRead
                                store.CountItems.Publish(getCount currentChannelId)
                                setSelectedItem (Selected item))

                        createToggleIconButton
                            item.IsReadLater
                            (string (services.Localizer["SetReadLater"]))
                            (Icons.Filled.Size16.Flag())
                            (Icons.Regular.Size16.Flag())
                            (fun value ->
                                let state = actionHandler.SetReadLater(item, value)
                                store.CurrentIsReadLater.Publish state.IsReadLater
                                setSelectedItem (Selected item))

                        createToggleIconButton
                            item.IsFavorite
                            (string (services.Localizer["SetFavorite"]))
                            (Icons.Filled.Size16.Star())
                            (Icons.Regular.Size16.Star())
                            (fun value ->
                                let state = actionHandler.SetFavorite(item, value)
                                store.CurrentIsFavorite.Publish state.IsFavorite
                                setSelectedItem (Selected item))

                        FluentButton'' {
                            Appearance ButtonAppearance.Transparent
                            IconStart(Icons.Regular.Size16.Delete())
                            style' "height: 20px;"
                            title' (string (services.Localizer["Delete"]))

                            OnClick(fun _ ->
                                actionHandler.Delete item |> ignore

                                let items =
                                    match feedItems with
                                    | NotLoadedFeedItemsList -> []
                                    | LoadedFeedItemsList items -> items

                                setFeedItems (LoadedFeedItemsList(items |> List.filter ((<>) item)))

                                match PageUtilities.getItemAfterDelete items item with
                                | Some nextItem -> setSelectedItem (Selected nextItem)
                                | None -> setSelectedItem NotSelected)
                        }

                        FluentButton'' {
                            Appearance ButtonAppearance.Transparent
                            IconStart(Icons.Regular.Size16.Bookmark())
                            style' "height: 20px;"
                            title' (string (services.Localizer["Categories"]))

                            OnClick(fun _ ->
                                task {
                                    let categories =
                                        match services.DataAccess.Categories.GetByChannelItemId item.Id with
                                        | Ok cats -> cats
                                        | Error ex ->
                                            logger.LogError(
                                                ex,
                                                "Database error getting categories for item Id={ItemId}",
                                                item.Id
                                            )

                                            []

                                    let options = DialogOptions()
                                    options.Data <- box categories
                                    options.Header.Title <- string (services.Localizer["Categories"])
                                    options.Alignment <- DialogAlignment.End
                                    options.Width <- "260px"
                                    options.Modal <- true
                                    let! _ = services.DialogService.ShowDrawerAsync<CategoriesPanel>(options)
                                    ()
                                })
                        }
                    }
            }
        }

    let feedItemsPane (store: IShareStore) (services: IServices) (logger: ILogger) (loadMore: unit -> unit) =
        div {
            class' "channel-item-content"
            style' "height: calc(100% - 108px);padding: 8px;box-sizing: border-box;"

            adapt {
                let! feedItems, _ = store.FeedItems.WithSetter()
                let! currentIsRead, _ = store.CurrentIsRead.WithSetter()
                let! currentIsReadLater, _ = store.CurrentIsReadLater.WithSetter()
                let! currentIsFavorite, _ = store.CurrentIsFavorite.WithSetter()
                let! selectedItem, setSelectedItem = store.SelectedChannelItem.WithSetter()

                let items =
                    match feedItems with
                    | NotLoadedFeedItemsList -> []
                    | LoadedFeedItemsList items -> items

                let channel (item: ChannelItem) =
                    getChannelSafe services.DataAccess logger item.ChannelId

                let channelName (item: ChannelItem) =
                    channel item |> Option.map (fun c -> c.Title) |> Option.defaultValue ""

                let isCurrent (item: ChannelItem) =
                    match selectedItem with
                    | NotSelected -> false
                    | Selected selected -> item.Id = selected.Id

                let isLastItem (item: ChannelItem) =
                    items |> List.tryLast |> Option.exists (fun last -> item.Id = last.Id)

                let addNextItems (item: ChannelItem) =
                    if isLastItem item && items.Length < store.CountItems.Value then
                        loadMore ()

                let selectedClass (item: ChannelItem) =
                    if isCurrent item then
                        "channel-item selected-channel-item"
                    else
                        "channel-item"

                let checkedIcon (item: ChannelItem) : Icon =
                    let isRead = if isCurrent item then currentIsRead else item.IsRead

                    if isRead then
                        Icons.Filled.Size16.CheckboxChecked()
                    else
                        Icons.Filled.Size16.CheckboxUnchecked()

                let readLaterIcon (item: ChannelItem) : Icon =
                    let isReadLater =
                        if isCurrent item then
                            currentIsReadLater
                        else
                            item.IsReadLater

                    if isReadLater then
                        Icons.Filled.Size16.Flag()
                    else
                        Icons.Regular.Size16.Flag()

                let favoriteIcon (item: ChannelItem) : Icon =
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

                    ItemContent(fun (item: ChannelItem) ->
                        addNextItems item

                        div {
                            class' (selectedClass item)
                            style' $"""color: var(--colorNeutralForeground{if item.IsRead then "2" else "1"});"""
                            onclick (fun _ -> setSelectedItem (Selected item))

                            div {
                                class' "channel-item-title"
                                title' item.Title
                                item.Title
                            }

                            FluentStack'' {
                                Orientation Orientation.Horizontal
                                HorizontalGap "2px"

                                FluentIcon'' {
                                    value (Navmenu.getChannelIcon (channel item, IconSize.Size16))
                                    style' "height: 16px;"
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

                                FluentIcon'' { Value(checkedIcon item) }
                                FluentIcon'' { Value(readLaterIcon item) }
                                FluentIcon'' { Value(favoriteIcon item) }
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

    let selectedItemContent (store: IShareStore) (jsRuntime: IJSRuntime) =
        div {
            class' "channel-item-content"
            style' "height: calc(100% - 108px);padding: 8px;box-sizing: border-box;"

            adapt {
                let! selectedItem, _ = store.SelectedChannelItem.WithSetter()
                let navigation = NextPreviousNavigation(store, jsRuntime)

                let contentHtml =
                    match selectedItem with
                    | NotSelected -> PageUtilities.getItemContent None
                    | Selected item -> PageUtilities.getItemContent (Some item)

                FluentCard'' {
                    id "contentCard"
                    style' "height: 100%;overflow: auto;"

                    FluentButton'' {
                        style' "position: absolute; top: 50%;left:25px;"
                        disabled navigation.IsPreviousDisabled
                        IconStart(Icons.Regular.Size20.ChevronLeft())
                        OnClick(fun _ -> navigation.MoveToPrevious)
                    }

                    FluentButton'' {
                        style' "position: absolute; top: 50%;right:15px;"
                        disabled navigation.IsNextDisabled
                        IconStart(Icons.Regular.Size20.ChevronRight())
                        OnClick(fun _ -> navigation.MoveToNext)
                    }

                    div {
                        style'
                            "height: 100%;overflow: auto;padding: 0 10px 0 15px;margin-right: 30px;margin-left: 25px;"

                        childContentRaw contentHtml
                    }
                }
            }
        }
