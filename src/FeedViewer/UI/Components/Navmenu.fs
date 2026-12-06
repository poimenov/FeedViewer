namespace FeedViewer.UI.Components

module Navmenu =
    open System
    open System.IO
    open Microsoft.AspNetCore.Components.Routing
    open Microsoft.FluentUI.AspNetCore.Components
    open FSharp.Data.Adaptive
    open Fun.Blazor
    open FeedViewer.Domain.Models
    open FeedViewer.Data
    open FeedViewer.Infrastructure
    open FeedViewer.Application.Types
    open FeedViewer.Application

    let getIconPath (channel: Channel option) =
        match channel with
        | None -> "icons/rss-button-orange.32.png"
        | Some channel ->
            let host = Uri(channel.Url).Host
            let files = Directory.GetFiles(AppSettings.IconsDirectoryPath, $"{host}.*")

            if files.Length > 0 then
                $"icons/{Path.GetFileName(files.[0])}"
            else
                "icons/rss-button-orange.32.png"

    let getIcon (src: String, size: IconSize) =
        let icon = Icon.FromImageUrl src
        Icon(String.Empty, IconVariant.Regular, size, icon.Content)

    let getChannelIcon (channel: Channel option, size: IconSize) = getIcon (getIconPath channel, size)

    let getChannelIcon20 (channel: Channel option) =
        getIcon (getIconPath channel, IconSize.Size20)

    let getNavLinks (channels: list<Channel>) =
        channels
        |> Seq.map (fun c ->
            let sizePx = sprintf "%dpx" (int IconSize.Size20)

            FluentNavItem'' {
                Href $"/channel/{c.Id}"
                Tooltip c.Title
                Match NavLinkMatch.Prefix

                childContent
                    [ FluentIcon'' {
                          Value(Icon.FromImageUrl(getIconPath (Some c)))
                          Width sizePx
                          height sizePx
                          style' $"height: {sizePx};"
                      }
                      span {
                          style' "white-space: nowrap; overflow: hidden; text-overflow: ellipsis;"

                          c.Title
                      } ]
            })

    let createNavigationMenu =
        html.injectWithNoKey
            (fun (store: IShareStore, hook: IComponentHook, dataAccess: IDataAccess, services: IServices) ->
                hook.AddInitializedTask(fun () ->
                    task {
                        Async.StartWithContinuations(
                            services.ChannelReader.ReadAllChannelsAsync(),
                            (fun _ ->
                                services.Navigation.NavigateTo(
                                    PageUtilities.getChannelIdRoute store.CurrentChannelId.Value
                                )),
                            (fun ex ->
                                services.NotificationService.ShowErrorToastAsync(
                                    "Error",
                                    ex.Message,
                                    Nullable<int>(),
                                    null,
                                    null
                                )
                                |> ignore

                                services.Navigation.NavigateTo "/channel/all"),
                            (fun _ -> ())
                        )
                    })

                let navCategoryExpanded = cval false
                let mutable navMenuRef: FluentNav = Unchecked.defaultof<FluentNav>

                adaptiview () {
                    let! isMenuOpen, setIsMenuOpen = store.IsMenuOpen.WithSetter()
                    let! isNavCategoryExpanded, setIsNavCategoryExpanded = navCategoryExpanded.WithSetter() // cval(false).WithSetter()

                    let styleWidth =
                        if isNavCategoryExpanded then
                            "width: 220px;"
                        else
                            "width: 200px;"

                    div {
                        class' "navmenu"

                        style' (
                            if store.IsMenuOpen.Value then
                                styleWidth
                            else
                                "width: 50px;"
                        )

                        div {
                            style' "padding-left: var(--spacingHorizontalL)"

                            FluentButton'' {
                                Title "Toggle navigation"
                                Appearance ButtonAppearance.Transparent
                                width "200px"

                                OnClick(fun _ ->
                                    task {
                                        if isMenuOpen then
                                            do! navMenuRef.CollapseAllCategoriesAsync()

                                        setIsMenuOpen (not isMenuOpen)
                                    })

                                IconStart(Icons.Regular.Size20.Navigation())
                            }
                        }

                        FluentNav'' {
                            Width "200px"
                            UseSingleExpanded true

                            childContent (
                                fragment {
                                    FluentNavItem'' {
                                        Href "/channel/all"
                                        Match NavLinkMatch.All
                                        IconRest(Icons.Regular.Size20.Document())
                                        Tooltip(string services.Localizer["All"])

                                        string (services.Localizer["All"])
                                    }

                                    FluentNavItem'' {
                                        Href "/channel/starred"
                                        Match NavLinkMatch.Prefix
                                        IconRest(Icons.Regular.Size20.Star())
                                        Tooltip(string services.Localizer["Favorites"])

                                        string (services.Localizer["Favorites"])
                                    }

                                    FluentNavItem'' {
                                        Href "/channel/readlater"
                                        Match NavLinkMatch.Prefix
                                        IconRest(Icons.Regular.Size20.Flag())
                                        Tooltip(string services.Localizer["ReadLater"])

                                        string (services.Localizer["ReadLater"])
                                    }

                                    FluentNavItem'' {
                                        Href "/channel/recentlyread"
                                        Match NavLinkMatch.Prefix
                                        IconRest(Icons.Regular.Size20.Clock())
                                        Tooltip(string services.Localizer["RecentlyRead"])

                                        string (services.Localizer["RecentlyRead"])
                                    }

                                    yield!
                                        dataAccess.ChannelsGroups.GetAll()
                                        |> Seq.map (fun g ->
                                            FluentNavCategory'' {
                                                Title g.Name
                                                Tooltip g.Name
                                                IconRest(Icons.Regular.Size20.Folder())
                                                ExpandedChanged(fun expanded -> setIsNavCategoryExpanded expanded)
                                                yield! dataAccess.Channels.GetByGroupId(Some g.Id) |> getNavLinks
                                            })

                                    yield! dataAccess.Channels.GetByGroupId None |> getNavLinks
                                }
                            )

                            ref (fun (nav: FluentNav) -> navMenuRef <- nav)
                        }
                    }
                })
