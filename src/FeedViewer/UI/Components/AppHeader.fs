namespace FeedViewer.UI.Components

module AppHeader =
    open System
    open System.IO
    open System.Linq
    open Microsoft.Extensions.Logging
    open Microsoft.FluentUI.AspNetCore.Components
    open Fun.Blazor
    open FeedViewer.Infrastructure.Services
    open FeedViewer.Infrastructure.AppSettings
    open FeedViewer.Application.Types
    open FeedViewer.UI.Components.UiComponents

    let render =
        html.inject
            (fun
                (store: IShareStore,
                 hook: IComponentHook,
                 exportImport: IExportImportService,
                 services: IServices,
                 logger: ILogger<IServices>) ->
                hook.AddFirstAfterRenderTask(fun _ ->
                    task {
                      try
                          let! themeSettings = services.ThemeService.GetThemeSettingsAsync()

                          if not (isNull (box themeSettings)) then
                              store.Theme.Publish themeSettings.Mode

                              if not (String.IsNullOrWhiteSpace themeSettings.Color) then
                                  store.AccentColor.Publish themeSettings.Color
                      with ex ->
                          logger.LogError(ex, "Error initializing theme settings")
                    })

                header {
                    class' "app-header"

                    div {
                        class' "app-header-content"

                        a {
                            onclick (fun _ -> services.LinkOpeningService.OpenUrl "https://www.fluentui-blazor.net/")

                            img {
                                src AppSettings.FavIconFileName
                                style { "height: 40px;cursor: pointer;" }
                                title' $"FluentUI Blazor"
                            }
                        }

                        FluentText'' {
                            Weight TextWeight.Bold
                            Size TextSize.Size600
                            class' "app-name"
                            title' $"v{typeof<AppSettings>.Assembly.GetName().Version}"

                            AppSettings.ApplicationName
                        }

                        div { class' "app-header-spacer" }

                        adapt {
                            let! theme = store.Theme
                            let! accentColor = store.AccentColor
                            let! cultureName = store.CultureName

                            let colors =
                                [ "Blue", "#036ac4"
                                  "Indigo", "#4f6bed"
                                  "Teal", "#008272"
                                  "Cyan", "#038387"
                                  "Purple", "#8764b8"
                                  "Pink", "#c239b3"
                                  "Green", "#107c10"
                                  "Gold", "#986f0b"
                                  "Orange", "#ca5010"
                                  "Red", "#d13438" ]

                            let colorItems =
                                fragment {
                                    for (label, accentHex) in colors do
                                        FluentMenuItem'' {
                                            role MenuItemRole.Radio

                                            checked' (
                                                not (isNull accentColor)
                                                && accentColor.Equals(accentHex, StringComparison.OrdinalIgnoreCase)
                                            )

                                            CheckedChanged(fun isChecked ->
                                                task {
                                                    if isChecked.GetValueOrDefault() then
                                                        let! isDark = services.ThemeService.IsDarkModeAsync()
                                                        let mode = if isDark then ThemeMode.Dark else ThemeMode.Light

                                                        let newThemeSettings =
                                                            ThemeSettings(Color = accentHex, Mode = mode)

                                                        do! services.ThemeService.SetThemeAsync newThemeSettings
                                                        store.AccentColor.Publish accentHex
                                                })

                                            FluentIcon'' {
                                                slot' "start"
                                                Value(Icons.Filled.Size20.RectangleLandscape())
                                                style' $"color:{accentHex};"
                                            }

                                            label
                                        }
                                }

                            let languageItems =
                                fragment {
                                    for (languageName, culture) in [ "English", "en-US"; "Русский", "ru-RU" ] do
                                        FluentMenuItem'' {
                                            role MenuItemRole.Radio
                                            checked' (cultureName = culture)

                                            CheckedChanged(fun isChecked ->
                                                task {
                                                    if isChecked.GetValueOrDefault() then
                                                        services.Options.Value.CultureName <- culture
                                                        services.Options.Value.ApplyCulture()
                                                        do! services.Options.Value.SaveAsync()
                                                        store.CultureName.Publish culture
                                                })

                                            languageName
                                        }
                                }

                            FluentButton'' {
                                Id "SettingsMenuButton"
                                Appearance ButtonAppearance.Transparent
                                IconStart(Icons.Regular.Size20.Settings())
                                title' (string (services.Localizer["Settings"]))
                            }

                            FluentMenu'' {
                                Trigger "SettingsMenuButton"

                                FluentMenuList'' {

                                    FluentMenuItem'' {
                                        OnClick(fun _ ->
                                            let folder =
                                                services.OpenDialogService.OpenFolder(
                                                    title = string (services.Localizer["SelectFolder"]),
                                                    multiSelect = false
                                                )

                                            if folder.Any() then
                                                let path = Path.Combine(folder.First(), "FeedViewer.opml")

                                                match exportImport.Export path with
                                                | Ok() -> ()
                                                | Error ex ->
                                                    logger.LogError(ex, "Error exporting OPML to {Path}", path)

                                                    services.NotificationService.ShowErrorToastAsync(
                                                        "Error",
                                                        ex.Message,
                                                        Nullable<int>(),
                                                        null,
                                                        null
                                                    )
                                                    |> ignore)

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
                                                let path = file.First()

                                                match exportImport.Import path with
                                                | Ok() ->
                                                    if store.IsLoading.Value = false then
                                                        store.IsLoading.Publish true

                                                        Async.StartWithContinuations(
                                                            services.ChannelReader.ReadAllChannelsAsync(),
                                                            (fun _ ->
                                                                store.NavMenuVersion.Publish(
                                                                    store.NavMenuVersion.Value + 1
                                                                )

                                                                services.Navigation.NavigateTo "/channel/all"
                                                                store.IsLoading.Publish false),
                                                            (fun ex ->
                                                                logger.LogError(
                                                                    ex,
                                                                    "Error reading channels after OPML import"
                                                                )

                                                                store.IsLoading.Publish false),
                                                            (fun _ -> ())
                                                        )
                                                | Error ex ->
                                                    logger.LogError(ex, "Error importing OPML from {Path}", path)

                                                    services.NotificationService.ShowErrorToastAsync(
                                                        "Error",
                                                        ex.Message,
                                                        Nullable<int>(),
                                                        null,
                                                        null
                                                    )
                                                    |> ignore)

                                        services.Localizer["Import"]

                                        FluentIcon'' {
                                            slot' "start"
                                            Value(Icons.Regular.Size20.ArrowImport())
                                        }
                                    }

                                    FluentMenuItem'' {
                                        OnClick(fun _ ->
                                            task {
                                                let! themeSettings = services.ThemeService.GetThemeSettingsAsync()

                                                let nextMode =
                                                    if themeSettings.Mode = ThemeMode.Dark then
                                                        ThemeMode.Light
                                                    else
                                                        ThemeMode.Dark

                                                let newThemeSettings =
                                                    ThemeSettings(Color = themeSettings.Color, Mode = nextMode)

                                                store.Theme.Publish nextMode
                                                do! services.ThemeService.SetThemeAsync newThemeSettings
                                            })

                                        FluentIcon'' {
                                            slot' "start"

                                            Value(
                                                if theme = ThemeMode.Dark then
                                                    Icons.Regular.Size20.WeatherSunny() :> Icon
                                                else
                                                    Icons.Regular.Size20.WeatherMoon() :> Icon
                                            )
                                        }

                                        span {
                                            services.Localizer[if theme = ThemeMode.Dark then
                                                                   "SwitchToLightMode"
                                                               else
                                                                   "SwitchToDarkMode"]
                                        }
                                    }

                                    FluentMenuItem'' {
                                        class' "scrollable-submenu"
                                        MenuItems colorItems

                                        FluentIcon'' {
                                            slot' "start"
                                            Value(Icons.Regular.Size20.Color())
                                        }

                                        services.Localizer["AccentColor"]
                                    }

                                    FluentMenuItem'' {
                                        class' "scrollable-submenu"
                                        MenuItems languageItems

                                        FluentIcon'' {
                                            slot' "start"
                                            Value(Icons.Regular.Size20.LocalLanguage())
                                        }

                                        services.Localizer["Language"]
                                    }

                                    FluentMenuItem'' {
                                        OnClick(fun _ -> services.Navigation.NavigateTo "/feeds")
                                        services.Localizer["OrganizeFeeds"]

                                        FluentIcon'' {
                                            slot' "start"
                                            Value(Icons.Regular.Size20.Rss())
                                        }
                                    }

                                    FluentMenuItem'' {
                                        OnClick(fun _ ->
                                            services.LinkOpeningService.OpenUrl
                                                "https://github.com/poimenov/FeedViewer")

                                        services.Localizer["GitHub"]

                                        FluentIcon'' {
                                            slot' "start"
                                            Value(Github())
                                        }
                                    }

                                }
                            }
                        }
                    }
                })
