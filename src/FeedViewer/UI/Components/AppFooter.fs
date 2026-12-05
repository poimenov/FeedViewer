namespace FeedViewer.UI.Components

module AppFooter =
    open Microsoft.JSInterop
    open Microsoft.FluentUI.AspNetCore.Components
    open Fun.Blazor
    open FeedViewer.Infrastructure.Services
    open FeedViewer.UI.Components.UiComponents

    let render =
        html.inject (fun (linkOpeningService: ILinkOpeningService, hook: IComponentHook, jsRuntime: IJSRuntime) ->
            hook.AddFirstAfterRenderTask(fun _ ->
                task {
                    let linkProvider = DotNetObjectReference.Create(OpenLinkProvider linkOpeningService)
                    jsRuntime.InvokeAsync("SetOpenLinkProvider", linkProvider) |> ignore
                })

            footer {
                class' "app-footer"

                a {
                    style' "cursor: pointer;"
                    onclick (fun _ -> linkOpeningService.OpenUrl "https://slaveoftime.github.io/Fun.Blazor.Docs/")
                    "Fun.Blazor"
                }

                FluentSpacer''

                a {
                    style' "cursor: pointer;"
                    onclick (fun _ -> linkOpeningService.OpenUrl "https://www.tryphotino.io")
                    "Photino"
                }
            })
