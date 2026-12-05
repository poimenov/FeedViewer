namespace FeedViewer.UI

module App =
    open Microsoft.AspNetCore.Components.Web
    open Microsoft.FluentUI.AspNetCore.Components
    open Fun.Blazor
    open Fun.Blazor.Router
    open FeedViewer.Domain.Models
    open FeedViewer.Application.Types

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
                    style' "color: var(--colorPaletteRedForeground1);"
                    string e
                })

            FluentToastProvider''
            FluentMessageBarProvider''
            FluentDialogProvider''
            div {
                class' "app-shell"

                FeedViewer.UI.Components.AppHeader.render

                div {
                    class' "main"

                    FeedViewer.UI.Components.Navmenu.createNavigationMenu

                    div {
                        class' "body-content"
                        style { overflowHidden }

                        div {
                            class' "content"
                            routes
                        }
                    }
                }

                FeedViewer.UI.Components.AppFooter.render
            }
        }
