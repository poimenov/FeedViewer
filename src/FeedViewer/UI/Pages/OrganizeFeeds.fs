namespace FeedViewer.UI.Pages

module OrganizeFeeds =
    open System
    open System.Linq
    open Microsoft.FluentUI.AspNetCore.Components
    open Microsoft.Extensions.Logging
    open Fun.Blazor
    open FeedViewer.Domain.Models
    open FeedViewer.Data.DataAccess
    open FeedViewer.Infrastructure.Services
    open FeedViewer.Application.Types
    open FeedViewer.Application
    open FeedViewer.UI.Dialogs.Dialogs
    open FeedViewer.UI.Components.Navmenu
    open FeedViewer.UI.Components.UiComponents

    let createOrganizeFeedsPage =
        html.inject (fun (store: IShareStore, hook: IComponentHook, services: IServices, logger: ILogger<IServices>) ->
            let showDbError (message: string) (ex: exn) =
                logger.LogError(ex, message)

                services.NotificationService.ShowErrorToastAsync("Error", ex.Message, Nullable<int>(), null, null)
                |> ignore

            let loadGroups () =
                match services.DataAccess.ChannelsGroups.GetAll() with
                | Ok groups -> groups
                | Error ex ->
                    showDbError "Database error getting channel groups" ex
                    []

            let loadChannels (groupId: int option) =
                match services.DataAccess.Channels.GetByGroupId groupId with
                | Ok channels -> channels
                | Error ex ->
                    showDbError $"Database error getting channels for GroupId={groupId}" ex
                    []

            hook.AddInitializedTask(fun () ->
                task {
                    store.FeedGroups.Publish(LoadedChannelGroupList(loadGroups ()))
                    store.SelectedFeedGroup.Publish NotSelectedGroup
                    store.FeedChannels.Publish(LoadedChannelsList(loadChannels None))
                })

            fragment {
                FluentStack'' {
                    Orientation Orientation.Horizontal
                    VerticalAlignment VerticalAlignment.Center
                    HorizontalGap "var(--spacingHorizontalM)"
                    style' "margin-bottom: var(--spacingVerticalM);"

                    FluentIcon'' { Value(Icons.Regular.Size24.Rss()) }

                    FluentText'' {
                        size TextSize.Size600
                        string (services.Localizer["OrganizeFeeds"])
                    }
                }

                adapt {
                    let! feedGroups, setFeedGroups = store.FeedGroups.WithSetter()
                    let! selectedFeedGroup, setSelectedFeedGroup = store.SelectedFeedGroup.WithSetter()
                    let! feedChannels, setFeedChannels = store.FeedChannels.WithSetter()
                    let! _cultureName = store.CultureName

                    let updateNavigation () =
                        store.NavMenuVersion.Publish(store.NavMenuVersion.Value + 1)

                    let disabledFeedGroupButtons =
                        match selectedFeedGroup with
                        | SelectedGroup sg -> sg.Id = 0
                        | NotSelectedGroup -> true

                    let folders =
                        match feedGroups with
                        | LoadedChannelGroupList foldersList -> ChannelGroup(0, "") :: foldersList
                        | _ -> []

                    let feeds =
                        match feedChannels with
                        | LoadedChannelsList feedsList -> feedsList.AsQueryable<Channel>()
                        | _ -> [].AsQueryable<Channel>()

                    let selectedFolderId =
                        match selectedFeedGroup with
                        | SelectedGroup group -> group.Id
                        | NotSelectedGroup -> 0

                    FluentGrid'' {
                        Spacing(1)
                        AdaptiveRendering true
                        Justify JustifyContent.FlexStart

                        FluentGridItem'' {
                            Xs 12

                            FluentSelect''<ChannelGroup, int> {
                                Label(string (services.Localizer["Folders"]))
                                LabelPosition LabelPosition.Before
                                LabelWidth "60px"
                                Items folders
                                OptionValue(fun x -> if isNull (box x) then 0 else x.Id)
                                OptionText(fun x -> if isNull (box x) then "" else x.Name)
                                Value selectedFolderId

                                ValueChanged(fun (id: int) ->
                                    match folders |> List.tryFind (fun folder -> folder.Id = id) with
                                    | Some group ->
                                        let groupId = PageUtilities.getFolderGroupId (SelectedGroup group)
                                        store.SelectedFeedGroup.Publish(SelectedGroup group)

                                        store.FeedChannels.Publish(LoadedChannelsList(loadChannels groupId))
                                    | None -> ())
                            }
                        }

                        FluentGridItem'' {
                            Xs 12

                            FluentStack'' {
                                Orientation Orientation.Horizontal
                                VerticalAlignment VerticalAlignment.Center
                                HorizontalGap "var(--spacingHorizontalS)"

                                FluentButton'' {
                                    IconStart(Icons.Regular.Size20.FolderAdd())
                                    title' (string (services.Localizer["AddNewFolder"]))

                                    OnClick(fun _ ->
                                        task {
                                            let data =
                                                DialogData<ChannelGroup>(ChannelGroup(0, ""), services.Localizer)

                                            let options =
                                                createDialogOptions
                                                    (string (services.Localizer["AddNewFolder"]))
                                                    "220px"
                                                    (box data)

                                            let! result =
                                                services.DialogService.ShowDialogAsync<FeedGroupDialog>(options)
                                                |> Async.AwaitTask

                                            if not result.Cancelled then
                                                let data = result.GetValue<DialogData<ChannelGroup>>()
                                                let group = data.Data

                                                match services.DataAccess.ChannelsGroups.Exists group.Name with
                                                | Error ex ->
                                                    showDbError $"Database error checking group '{group.Name}'" ex
                                                | Ok true -> ()
                                                | Ok false ->
                                                    match services.DataAccess.ChannelsGroups.Create group with
                                                    | Error ex ->
                                                        showDbError $"Database error creating group '{group.Name}'" ex
                                                    | Ok _ ->
                                                        store.FeedGroups.Publish(
                                                            LoadedChannelGroupList(loadGroups ())
                                                        )

                                                        updateNavigation ()
                                            else
                                                ()
                                        })

                                    string (services.Localizer["AddFolder"])
                                }

                                FluentButton'' {
                                    IconStart(Icons.Regular.Size20.Edit())
                                    title' (string (services.Localizer["EditCurrentFolder"]))
                                    Disabled disabledFeedGroupButtons

                                    OnClick(fun _ ->
                                        task {
                                            let group =
                                                match selectedFeedGroup with
                                                | SelectedGroup sg ->
                                                    match services.DataAccess.ChannelsGroups.GetById sg.Id with
                                                    | Ok groupOpt ->
                                                        groupOpt |> Option.defaultValue (ChannelGroup(0, ""))
                                                    | Error ex ->
                                                        showDbError $"Database error getting group Id={sg.Id}" ex
                                                        ChannelGroup(0, "")
                                                | NotSelectedGroup -> ChannelGroup(0, "")

                                            let data = DialogData<ChannelGroup>(group, services.Localizer)

                                            if group.Id <> 0 then
                                                let options =
                                                    createDialogOptions
                                                        (string (services.Localizer["EditFolder"]))
                                                        "220px"
                                                        (box data)

                                                let! result =
                                                    services.DialogService.ShowDialogAsync<FeedGroupDialog>(options)
                                                    |> Async.AwaitTask

                                                if not result.Cancelled then
                                                    let resultData = result.GetValue<DialogData<ChannelGroup>>()
                                                    let folder = resultData.Data

                                                    let shouldUpdate =
                                                        if folder.Name <> group.Name then
                                                            match
                                                                services.DataAccess.ChannelsGroups.Exists folder.Name
                                                            with
                                                            | Ok exists -> not exists
                                                            | Error ex ->
                                                                showDbError
                                                                    $"Database error checking group '{folder.Name}'"
                                                                    ex

                                                                false
                                                        else
                                                            true

                                                    if shouldUpdate then
                                                        match services.DataAccess.ChannelsGroups.Update folder with
                                                        | Error ex ->
                                                            showDbError
                                                                $"Database error updating group Id={folder.Id}"
                                                                ex
                                                        | Ok() ->
                                                            store.FeedGroups.Publish(
                                                                LoadedChannelGroupList(loadGroups ())
                                                            )

                                                            updateNavigation ()
                                                    else
                                                        ()
                                                else
                                                    ()
                                            else
                                                ()
                                        })

                                    string (services.Localizer["EditFolder"])
                                }

                                FluentButton'' {
                                    IconStart(Icons.Regular.Size20.Delete())
                                    title' (string (services.Localizer["RemoveCurrentFolder"]))
                                    Disabled disabledFeedGroupButtons

                                    OnClick(fun _ ->
                                        task {
                                            let group =
                                                match selectedFeedGroup with
                                                | SelectedGroup sg -> sg
                                                | NotSelectedGroup -> ChannelGroup(0, "")

                                            let confirmMessage =
                                                string (services.Localizer["Folder"])
                                                + $" \"{group.Name}\" "
                                                + string (services.Localizer["WillBeRemoved"])
                                                + ". "
                                                + string (services.Localizer["AreYouSure"])

                                            if group.Id <> 0 then
                                                let! result =
                                                    services.DialogService.ShowConfirmationAsync(
                                                        confirmMessage,
                                                        string (services.Localizer["Delete"]),
                                                        string (services.Localizer["RemoveCurrentFolder"]),
                                                        string (services.Localizer["Cancel"])
                                                    )
                                                    |> Async.AwaitTask

                                                match result.Cancelled with
                                                | true -> ()
                                                | false ->
                                                    match services.DataAccess.ChannelsGroups.Delete group.Id with
                                                    | Error ex ->
                                                        showDbError $"Database error deleting group Id={group.Id}" ex
                                                    | Ok() ->
                                                        setSelectedFeedGroup NotSelectedGroup

                                                        store.FeedGroups.Publish(
                                                            LoadedChannelGroupList(loadGroups ())
                                                        )

                                                        store.FeedChannels.Publish(
                                                            LoadedChannelsList(loadChannels None)
                                                        )

                                                        updateNavigation ()
                                            else
                                                ()
                                        })


                                    string (services.Localizer["RemoveFolder"])
                                }

                                FluentButton'' {
                                    IconStart(Icons.Regular.Size20.Rss())
                                    title' (string (services.Localizer["AddFeedToCurrentFolder"]))

                                    OnClick(fun _ ->
                                        task {
                                            let groupId = PageUtilities.getFolderGroupId selectedFeedGroup

                                            let data = DialogData(String.Empty, services.Localizer)

                                            let options =
                                                createDialogOptions
                                                    (string (services.Localizer["AddFeedToCurrentFolder"]))
                                                    "220px"
                                                    (box data)

                                            let! result =
                                                services.DialogService.ShowDialogAsync<AddFeedDialog>(options)
                                                |> Async.AwaitTask

                                            if not result.Cancelled then
                                                let data = result.GetValue<DialogData<string>>()
                                                let url = data.Data

                                                if not (String.IsNullOrWhiteSpace url) then
                                                    match services.DataAccess.Channels.Exists url with
                                                    | Error ex ->
                                                        showDbError $"Database error checking channel '{url}'" ex
                                                    | Ok true -> ()
                                                    | Ok false ->
                                                        match
                                                            services.DataAccess.Channels.Create(
                                                                Channel(
                                                                    0,
                                                                    groupId,
                                                                    String.Empty,
                                                                    None,
                                                                    None,
                                                                    url,
                                                                    None,
                                                                    None
                                                                )
                                                            )
                                                        with
                                                        | Error ex ->
                                                            showDbError $"Database error creating channel '{url}'" ex
                                                        | Ok channelId ->
                                                            let! _ =
                                                                services.ChannelReader.ReadChannelAsync channelId
                                                                |> Async.StartAsTask
                                                                |> Async.AwaitTask

                                                            store.FeedChannels.Publish(
                                                                LoadedChannelsList(loadChannels groupId)
                                                            )

                                                            updateNavigation ()
                                                else
                                                    ()
                                            else
                                                ()
                                        })

                                    string (services.Localizer["AddFeed"])
                                }
                            }
                        }

                        FluentGridItem'' {
                            Xs 12

                            FluentCard'' {
                                class' "card"

                                FluentDataGrid'' {
                                    Items feeds
                                    GenerateHeader DataGridGeneratedHeaderType.None
                                    EmptyContent(string (services.Localizer["NoFeeds"]))

                                    TemplateColumn'' {
                                        width "60px"

                                        ChildContent(fun (c: Channel) ->
                                            img {
                                                src (getIconPath (Some c))
                                                style' "width: 20px; height: 20px;cursor: pointer;"
                                                title' (string (services.Localizer["OpenSiteInBrowser"]))

                                                onclick (
                                                    "window.openLinkProvider.invokeMethodAsync('OpenLink', '"
                                                    + (if c.Link.IsSome then c.Link.Value else c.Url)
                                                    + "');"
                                                )
                                            })
                                    }

                                    TemplateColumn'' {
                                        width "70px"

                                        ChildContent(fun (c: Channel) ->
                                            span {
                                                match services.DataAccess.Channels.GetChannelUnreadCount c.Id with
                                                | Ok cnt -> cnt
                                                | Error ex ->
                                                    logger.LogError(
                                                        ex,
                                                        "Database error getting unread count for channel Id={ChannelId}",
                                                        c.Id
                                                    )

                                                    0
                                            })
                                    }

                                    TemplateColumn'' {
                                        ChildContent(fun (c: Channel) ->
                                            a {
                                                href c.Url
                                                onclick "OpenLink()"
                                                c.Title
                                            })
                                    }

                                    TemplateColumn'' {
                                        width "175px"

                                        ChildContent(fun (c: Channel) ->
                                            FluentButton'' {
                                                Appearance ButtonAppearance.Transparent
                                                IconStart(Icons.Regular.Size20.Edit())

                                                OnClick(fun _ ->
                                                    task {
                                                        let feed =
                                                            match services.DataAccess.Channels.Get c.Id with
                                                            | Ok(Some ch) -> ch
                                                            | Ok None -> c
                                                            | Error ex ->
                                                                showDbError
                                                                    $"Database error getting channel Id={c.Id}"
                                                                    ex

                                                                c

                                                        let data =
                                                            DialogData(
                                                                ChannelEdit(feed, folders),
                                                                services.Localizer
                                                            )

                                                        let options =
                                                            createDialogOptions
                                                                (string (services.Localizer["EditFeedChannel"]))
                                                                "300px"
                                                                (box data)

                                                        let! result =
                                                            services.DialogService.ShowDialogAsync<EditFeedDialog>(
                                                                options
                                                            )
                                                            |> Async.AwaitTask

                                                        if not result.Cancelled then
                                                            let resultData =
                                                                result.GetValue<DialogData<ChannelEdit>>()

                                                            match
                                                                services.DataAccess.Channels.Update
                                                                    resultData.Data.Channel
                                                            with
                                                            | Error ex ->
                                                                showDbError
                                                                    $"Database error updating channel Id={resultData.Data.Channel.Id}"
                                                                    ex
                                                            | Ok() ->
                                                                store.FeedChannels.Publish(
                                                                    LoadedChannelsList(
                                                                        loadChannels resultData.Data.Channel.GroupId
                                                                    )
                                                                )

                                                                let groupId =
                                                                    resultData.Data.Channel.GroupId
                                                                    |> Option.defaultValue 0

                                                                let group =
                                                                    match groupId with
                                                                    | 0 -> NotSelectedGroup
                                                                    | x ->
                                                                        folders
                                                                        |> List.tryFind (fun f -> f.Id = x)
                                                                        |> Option.map SelectedGroup
                                                                        |> Option.defaultValue NotSelectedGroup

                                                                store.SelectedFeedGroup.Publish group

                                                                updateNavigation ()
                                                        else
                                                            ()
                                                    })

                                                string (services.Localizer["Edit"])
                                            })
                                    }

                                    TemplateColumn'' {
                                        width "155px"

                                        ChildContent(fun (c: Channel) ->
                                            FluentButton'' {
                                                Appearance ButtonAppearance.Transparent
                                                IconStart(Icons.Regular.Size20.Delete())

                                                OnClick(fun _ ->
                                                    task {
                                                        let! result =
                                                            services.DialogService.ShowConfirmationAsync(
                                                                string (services.Localizer["Feed"])
                                                                + $" \"{c.Title}\" "
                                                                + string (services.Localizer["WillBeRemoved"])
                                                                + ". "
                                                                + string (services.Localizer["AreYouSure"]),
                                                                string (services.Localizer["Delete"]),
                                                                string (services.Localizer["RemoveCurrentFeed"]),
                                                                string (services.Localizer["Cancel"])
                                                            )
                                                            |> Async.AwaitTask

                                                        match result.Cancelled with
                                                        | true -> ()
                                                        | false ->
                                                            match services.DataAccess.Channels.Delete c.Id with
                                                            | Error ex ->
                                                                showDbError
                                                                    $"Database error deleting channel Id={c.Id}"
                                                                    ex
                                                            | Ok() ->
                                                                store.FeedChannels.Publish(
                                                                    LoadedChannelsList(loadChannels c.GroupId)
                                                                )

                                                                updateNavigation ()
                                                    })

                                                string (services.Localizer["Delete"])
                                            })
                                    }
                                }
                            }
                        }
                    }
                }
            })
