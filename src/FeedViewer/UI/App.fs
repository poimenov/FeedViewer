namespace FeedViewer.UI

module App =
    open Microsoft.AspNetCore.Components.Web
    open Microsoft.FluentUI.AspNetCore.Components
    open Fun.Blazor
    open Fun.Blazor.Router
    open FeedViewer.Infrastructure.Services

    let routes =
        html.route
            [| routeCi "/channel/all" (Pages.ContentPage.createContentPage AllUnread)
               routeCi "/channel/readlater" (Pages.ContentPage.createContentPage ReadLater)
               routeCi "/channel/starred" (Pages.ContentPage.createContentPage Starred)
               routeCi "/channel/recentlyread" (Pages.ContentPage.createContentPage RecentlyRead)
               routeCif "/channel/%i" (fun x -> Pages.ContentPage.createContentPage (ByChannelId x))
               routeCif "/group/%i" (fun x -> Pages.ContentPage.createContentPage (ByGroupId x))
               routeCif "/category/%i" (fun x -> Pages.ContentPage.createContentPage (ByCategoryId x))
               routeCif "/search/%s" (fun x -> Pages.ContentPage.createContentPage (BySearchString x))
               routeCi "/feeds" Pages.OrganizeFeeds.createOrganizeFeedsPage
               routeAny (Pages.ContentPage.createContentPage AllUnread) |]

    let main =
        ErrorBoundary'' {
            ErrorContent(fun e ->
                FluentLabel'' {
                    style' "color: var(--colorPaletteRedForeground1);"
                    string e
                })

            FluentToastProvider''
            FluentMessageBarProvider''
            FluentDialogProvider''
            FluentTooltipProvider''

            div {
                class' "app-shell"

                Components.AppHeader.render

                div {
                    class' "main"

                    Components.Navmenu.createNavigationMenu

                    div {
                        class' "body-content"
                        style { overflowHidden }

                        div {
                            class' "content"
                            routes
                        }
                    }
                }

                Components.AppFooter.render
            }
        }
