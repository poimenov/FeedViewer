namespace FeedViewer.UI

module App =
    open System.IO
    open System.Linq
    open Microsoft.AspNetCore.Components.Web
    open Microsoft.Extensions.Options
    open Microsoft.FluentUI.AspNetCore.Components
    open Microsoft.FluentUI.AspNetCore.Components.Extensions
    open Microsoft.JSInterop
    open Fun.Blazor
    open Fun.Blazor.Router
    open FeedViewer.Domain.Models
    open FeedViewer.Data.DataAccess
    open FeedViewer.Infrastructure.Services
    open FeedViewer.Infrastructure.AppSettings
    open FeedViewer.Application.Types
    open FeedViewer.Application
    open FeedViewer.UI.Components.UiComponents
    open FeedViewer.UI.Pages.ContentPage
    open FeedViewer.UI.Pages.OrganizeFeeds
    open FeedViewer.UI.Components.Navmenu

    let appHeader =
        html.inject
            (fun
                (store: IShareStore,
                 hook: IComponentHook,
                 options: IOptions<AppSettings>,
                 exportImport: IExportImportService,
                 services: IServices) ->
                hook.AddInitializedTask(fun _ -> task { store.Limit.Publish options.Value.DefaultLimit })

                FluentHeader'' {
                    FluentStack'' {
                        Orientation Orientation.Horizontal
                        HorizontalGap 2

                        img {
                            src AppSettings.FavIconFileName
                            style { height "40px" }
                        }

                        FluentLabel'' {
                            Typo Typography.H2
                            Color Color.Fill
                            style' "cursor: default;"
                            title' $"v{typeof<AppSettings>.Assembly.GetName().Version}"
                            AppSettings.ApplicationName
                        }

                        FluentSpacer''

                        adapt {
                            let! isOpen = store.IsSettingsOpen.WithSetter()
                            let! theme = store.Theme
                            let! accentColor = store.AccentColor

                            FluentDesignTheme'' {
                                StorageName "theme"
                                Mode theme
                                OfficeColor accentColor

                                OnLoaded(fun args ->
                                    if args.IsDark then
                                        store.Theme.Publish DesignThemeModes.Dark

                                    store.AccentColor.Publish(
                                        if args.OfficeColor.HasValue then
                                            args.OfficeColor.Value
                                        else
                                            OfficeColor.Default
                                    ))
                            }

                            FluentButton'' {
                                Id "SettingsMenuButton"
                                Appearance Appearance.Accent
                                IconStart(Icons.Regular.Size20.Settings())
                                title' (string (services.Localizer["Settings"]))
                                OnClick(fun _ -> store.IsSettingsOpen.Publish not)
                            }

                            FluentMenu'' {
                                Anchor "SettingsMenuButton"
                                Open' isOpen
                                UseMenuService false

                                FluentMenuItem'' {
                                    OnClick(fun _ ->
                                        let folder =
                                            services.OpenDialogService.OpenFolder(
                                                title = string (services.Localizer["SelectFolder"]),
                                                multiSelect = false
                                            )

                                        if folder.Any() then
                                            Path.Combine(folder.First(), "FeedViewer.opml") |> exportImport.Export)

                                    services.Localizer["Export"]

                                    FluentIcon'' {
                                        slot' "start"
                                        Value(Icons.Regular.Size20.ArrowExport())
                                    }
                                }

                                FluentMenuItem'' {
                                    OnClick(fun _ ->
                                        let file =
                                            services.OpenDialogService.OpenFile(
                                                title = string (services.Localizer["SelectOpmlFile"]),
                                                multiSelect = false,
                                                filters = [| ("Opml file", [| "opml" |]) |]
                                            )

                                        if file.Any() then
                                            file.First() |> exportImport.Import

                                        Async.StartWithContinuations(
                                            services.ChannelReader.ReadAllChannelsAsync(),
                                            (fun _ ->
                                                //refresh navmenu
                                                store.IsMenuOpen.Publish false
                                                store.IsMenuOpen.Publish true
                                                //navigate to all channels
                                                services.Navigation.NavigateTo "/channel/all"),
                                            (fun ex -> printfn "%A" ex),
                                            (fun _ -> ())
                                        ))

                                    services.Localizer["Import"]

                                    FluentIcon'' {
                                        slot' "start"
                                        Value(Icons.Regular.Size20.ArrowImport())
                                    }
                                }

                                FluentMenuItem'' {
                                    OnClick(fun _ ->
                                        store.Theme.Publish(
                                            if theme = DesignThemeModes.Dark then
                                                DesignThemeModes.Light
                                            else
                                                DesignThemeModes.Dark
                                        ))

                                    if theme = DesignThemeModes.Dark then
                                        services.Localizer["SwitchToLightMode"]
                                    else
                                        services.Localizer["SwitchToDarkMode"]

                                    FluentIcon'' {
                                        slot' "start"

                                        Value(
                                            if theme = DesignThemeModes.Dark then
                                                Icons.Regular.Size20.WeatherSunny() :> Icon
                                            else
                                                Icons.Regular.Size20.WeatherMoon() :> Icon
                                        )
                                    }
                                }

                                let colors = System.Enum.GetValues<OfficeColor>()

                                let getCustomColor (color: OfficeColor) : string =
                                    match color with
                                    | OfficeColor.Default -> "#036ac4"
                                    | c -> c.ToAttributeValue()

                                FluentMenuItem'' {
                                    MenuItems(
                                        fragment {
                                            for c in colors do
                                                FluentMenuItem'' {
                                                    OnClick(fun _ -> store.AccentColor.Publish c)
                                                    Checked(c = accentColor)

                                                    FluentIcon'' {
                                                        slot' "start"
                                                        Value(Icons.Filled.Size20.RectangleLandscape())
                                                        Color Color.Custom
                                                        CustomColor(getCustomColor c)
                                                    }

                                                    c.GetDisplayName()
                                                }
                                        }
                                    )

                                    FluentIcon'' {
                                        slot' "start"
                                        Value(Icons.Regular.Size20.Color())
                                    }

                                    services.Localizer["AccentColor"]
                                }

                                FluentMenuItem'' {
                                    OnClick(fun _ -> services.Navigation.NavigateTo "/feeds")
                                    services.Localizer["OrganizeFeeds"]

                                    FluentIcon'' {
                                        slot' "start"
                                        Value(Icons.Regular.Size20.AppsListDetail())
                                    }
                                }

                                FluentMenuItem'' {
                                    OnClick(fun _ ->
                                        services.LinkOpeningService.OpenUrl "https://github.com/poimenov/FeedViewer")

                                    services.Localizer["GitHub"]

                                    FluentIcon'' {
                                        slot' "start"
                                        Value(Github())
                                    }
                                }
                            }
                        }
                    }
                })

    let appFooter =
        html.inject (fun (los: ILinkOpeningService, hook: IComponentHook, jsRuntime: IJSRuntime) ->
            hook.AddFirstAfterRenderTask(fun _ ->
                task {

                    let losObjRef = DotNetObjectReference.Create(OpenLinkProvider los)
                    jsRuntime.InvokeAsync("SetOpenLinkProvider", losObjRef) |> ignore
                })

            FluentFooter'' {
                FluentAnchor'' {
                    Appearance Appearance.Hypertext
                    href "#"
                    OnClick(fun _ -> los.OpenUrl "https://slaveoftime.github.io/Fun.Blazor.Docs/")
                    "Fun.Blazor"
                }

                FluentSpacer''

                FluentAnchor'' {
                    Appearance Appearance.Hypertext
                    href "#"
                    OnClick(fun _ -> los.OpenUrl "https://www.tryphotino.io")
                    "Photino"
                }
            })

    let routes =
        html.route
            [| routeCi "/channel/all" (FeedViewer.UI.Pages.ContentPage.createContentPage AllUnread)
               routeCi "/channel/readlater" (FeedViewer.UI.Pages.ContentPage.createContentPage ReadLater)
               routeCi "/channel/starred" (FeedViewer.UI.Pages.ContentPage.createContentPage Starred)
               routeCi "/channel/recentlyread" (FeedViewer.UI.Pages.ContentPage.createContentPage RecentlyRead)
               routeCif "/channel/%i" (fun x -> FeedViewer.UI.Pages.ContentPage.createContentPage (ByChannelId x))
               routeCif "/group/%i" (fun x -> FeedViewer.UI.Pages.ContentPage.createContentPage (ByGroupId x))
               routeCif "/category/%i" (fun x -> FeedViewer.UI.Pages.ContentPage.createContentPage (ByCategoryId x))
               routeCif "/search/%s" (fun x -> FeedViewer.UI.Pages.ContentPage.createContentPage (BySearchString x))
               routeCi "/feeds" FeedViewer.UI.Pages.OrganizeFeeds.createOrganizeFeedsPage
               routeAny (FeedViewer.UI.Pages.ContentPage.createContentPage AllUnread) |]

    let main =
        ErrorBoundary'' {
            ErrorContent(fun e ->
                FluentLabel'' {
                    Color Color.Error
                    string e
                })

            FluentToastProvider''
            FluentDialogProvider''
            FluentMenuProvider''
            FluentDesignTheme'' { StorageName "theme" }

            FluentLayout'' {
                appHeader

                FluentStack'' {
                    Width "100%"
                    class' "main"
                    Orientation Orientation.Horizontal

                    FeedViewer.UI.Components.Navmenu.createNavigationMenu

                    FluentBodyContent'' {
                        class' "body-content"
                        style { overflowHidden }

                        div {
                            class' "content"
                            routes
                        }
                    }
                }

                appFooter
            }
        }
