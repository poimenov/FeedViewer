namespace FeedViewer.UI.Pages

module OrganizeFeeds =
    open System
    open System.Linq
    open Microsoft.FluentUI.AspNetCore.Components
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
        html.inject
            (fun
                (store: IShareStore,
                 hook: IComponentHook,
                 dataAccess: IDataAccess,
                 services: IServices,
                 dialogs: IDialogService) ->
                hook.AddInitializedTask(fun () ->
                    task {
                        store.FeedGroups.Publish(LoadedChannelGroupList(dataAccess.ChannelsGroups.GetAll()))
                        store.SelectedFeedGroup.Publish NotSelectedGroup
                        store.FeedChannels.Publish(LoadedChannelsList(dataAccess.Channels.GetByGroupId None))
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

                        let updateNavigation () =
                            store.IsMenuOpen.Publish false
                            store.IsMenuOpen.Publish true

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

                                            store.FeedChannels.Publish(
                                                LoadedChannelsList(dataAccess.Channels.GetByGroupId groupId)
                                            )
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
                                                    dialogs.ShowDialogAsync<FeedGroupDialog>(options)
                                                    |> Async.AwaitTask

                                                if not result.Cancelled then
                                                    let data = result.GetValue<DialogData<ChannelGroup>>()
                                                    let group = data.Data

                                                    if not (dataAccess.ChannelsGroups.Exists group.Name) then
                                                        dataAccess.ChannelsGroups.Create group |> ignore

                                                        store.FeedGroups.Publish(
                                                            LoadedChannelGroupList(dataAccess.ChannelsGroups.GetAll())
                                                        )

                                                        updateNavigation ()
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
                                                        dataAccess.ChannelsGroups.GetById sg.Id
                                                        |> Option.defaultValue (ChannelGroup(0, ""))
                                                    | NotSelectedGroup -> ChannelGroup(0, "")

                                                let data = DialogData<ChannelGroup>(group, services.Localizer)

                                                if group.Id <> 0 then
                                                    let options =
                                                        createDialogOptions
                                                            (string (services.Localizer["EditFolder"]))
                                                            "220px"
                                                            (box data)

                                                    let! result =
                                                        dialogs.ShowDialogAsync<FeedGroupDialog>(options)
                                                        |> Async.AwaitTask

                                                    if not result.Cancelled then
                                                        let resultData = result.GetValue<DialogData<ChannelGroup>>()
                                                        let folder = resultData.Data

                                                        let shouldUpdate =
                                                            if folder.Name <> group.Name then
                                                                not (dataAccess.ChannelsGroups.Exists folder.Name)
                                                            else
                                                                true

                                                        if shouldUpdate then
                                                            dataAccess.ChannelsGroups.Update folder |> ignore

                                                            store.FeedGroups.Publish(
                                                                LoadedChannelGroupList(
                                                                    dataAccess.ChannelsGroups.GetAll()
                                                                )
                                                            )

                                                            updateNavigation ()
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
                                                        dialogs.ShowConfirmationAsync(
                                                            confirmMessage,
                                                            string (services.Localizer["Delete"]),
                                                            string (services.Localizer["RemoveCurrentFolder"]),
                                                            string (services.Localizer["Cancel"])
                                                        )
                                                        |> Async.AwaitTask

                                                    if not result.Cancelled then
                                                        dataAccess.ChannelsGroups.Delete group.Id |> ignore
                                                        setSelectedFeedGroup NotSelectedGroup

                                                        store.FeedGroups.Publish(
                                                            LoadedChannelGroupList(dataAccess.ChannelsGroups.GetAll())
                                                        )

                                                        updateNavigation ()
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
                                                    dialogs.ShowDialogAsync<AddFeedDialog>(options) |> Async.AwaitTask

                                                if not result.Cancelled then
                                                    let data = result.GetValue<DialogData<string>>()
                                                    let url = data.Data

                                                    if
                                                        not (String.IsNullOrWhiteSpace url)
                                                        && not (dataAccess.Channels.Exists url)
                                                    then
                                                        let channelId =
                                                            dataAccess.Channels.Create(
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

                                                        let! channel =
                                                            services.ChannelReader.ReadChannelAsync channelId
                                                            |> Async.StartAsTask
                                                            |> Async.AwaitTask

                                                        store.FeedChannels.Publish(
                                                            LoadedChannelsList(
                                                                dataAccess.Channels.GetByGroupId groupId
                                                            )
                                                        )

                                                        updateNavigation ()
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
                                                span { dataAccess.Channels.GetChannelUnreadCount(c.Id) })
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
                                            width "140px"

                                            ChildContent(fun (c: Channel) ->
                                                FluentButton'' {
                                                    Appearance ButtonAppearance.Transparent
                                                    IconStart(Icons.Regular.Size20.Edit())

                                                    OnClick(fun _ ->
                                                        task {
                                                            let feed =
                                                                dataAccess.Channels.Get(c.Id)
                                                                |> Option.defaultValue c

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
                                                                dialogs.ShowDialogAsync<EditFeedDialog>(options)
                                                                |> Async.AwaitTask

                                                            if not result.Cancelled then
                                                                let resultData =
                                                                    result.GetValue<DialogData<ChannelEdit>>()

                                                                dataAccess.Channels.Update resultData.Data.Channel

                                                                store.FeedChannels.Publish(
                                                                    LoadedChannelsList(
                                                                        dataAccess.Channels.GetByGroupId
                                                                            resultData.Data.Channel.GroupId
                                                                    )
                                                                )

                                                                let groupId =
                                                                    resultData.Data.Channel.GroupId
                                                                    |> Option.defaultValue 0

                                                                let group =
                                                                    match groupId with
                                                                    | 0 -> NotSelectedGroup
                                                                    | x ->
                                                                        SelectedGroup(
                                                                            folders
                                                                            |> List.filter (fun x -> x.Id = groupId)
                                                                            |> List.head
                                                                        )

                                                                store.SelectedFeedGroup.Publish group

                                                                updateNavigation ()
                                                        })

                                                    string (services.Localizer["Edit"])
                                                })
                                        }

                                        TemplateColumn'' {
                                            width "140px"

                                            ChildContent(fun (c: Channel) ->
                                                FluentButton'' {
                                                    Appearance ButtonAppearance.Transparent
                                                    IconStart(Icons.Regular.Size20.Delete())

                                                    OnClick(fun _ ->
                                                        task {
                                                            let! result =
                                                                dialogs.ShowConfirmationAsync(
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

                                                            if not result.Cancelled then
                                                                dataAccess.Channels.Delete c.Id |> ignore

                                                                store.FeedChannels.Publish(
                                                                    LoadedChannelsList(
                                                                        dataAccess.Channels.GetByGroupId c.GroupId
                                                                    )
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
