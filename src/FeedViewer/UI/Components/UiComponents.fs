namespace FeedViewer.UI.Components

module UiComponents =
    open System
    open Microsoft.AspNetCore.Components
    open Microsoft.JSInterop
    open Microsoft.FluentUI.AspNetCore.Components
    open Fun.Blazor
    open FSharp.Data.Adaptive
    open FeedViewer.Domain.Models
    open FeedViewer.Application
    open FeedViewer.Infrastructure.Services
    open FeedViewer.Application.Types

    type OpenLinkProvider(linkOpeningService: ILinkOpeningService) =
        [<JSInvokable>]
        member _.OpenLink(link: string) = linkOpeningService.OpenUrl link

    type Github() =
        inherit
            Icon(
                "GitHub",
                IconVariant.Regular,
                IconSize.Size20,
                @"<path fill-rule=""evenodd"" clip-rule=""evenodd"" d=""M10.178 0C4.55 0 0 4.583 0 10.254c0 4.533 2.915 8.369 6.959 9.727 0.506 0.102 0.691 -0.221 0.691 -0.492 0 -0.238 -0.017 -1.053 -0.017 -1.901 -2.831 0.611 -3.421 -1.222 -3.421 -1.222 -0.455 -1.188 -1.129 -1.494 -1.129 -1.494 -0.927 -0.628 0.068 -0.628 0.068 -0.628 1.028 0.068 1.567 1.053 1.567 1.053 0.91 1.562 2.376 1.12 2.966 0.849 0.084 -0.662 0.354 -1.12 0.64 -1.375 -2.258 -0.238 -4.634 -1.12 -4.634 -5.059 0 -1.12 0.404 -2.037 1.045 -2.75 -0.101 -0.255 -0.455 -1.307 0.101 -2.716 0 0 0.859 -0.272 2.797 1.053a9.786 9.786 0 0 1 2.545 -0.34c0.859 0 1.735 0.119 2.544 0.34 1.938 -1.324 2.797 -1.053 2.797 -1.053 0.556 1.409 0.202 2.462 0.101 2.716 0.657 0.713 1.045 1.63 1.045 2.75 0 3.939 -2.376 4.804 -4.651 5.059 0.371 0.323 0.691 0.934 0.691 1.901 0 1.375 -0.017 2.479 -0.017 2.818 0 0.272 0.185 0.594 0.691 0.493 4.044 -1.358 6.959 -5.195 6.959 -9.727C20.356 4.583 15.789 0 10.178 0z""/>"
            )

    type ToggleIconButton() =
        inherit FunBlazorComponent()

        [<Parameter>] member val Value = false with get, set
        [<Parameter>] member val Title = "" with get, set
        [<Parameter>] member val CheckedIcon = Unchecked.defaultof<Icon> with get, set
        [<Parameter>] member val UncheckedIcon = Unchecked.defaultof<Icon> with get, set
        [<Parameter>] member val OnValueChanged = Unchecked.defaultof<EventCallback<bool>> with get, set

        override this.Render() =
            adapt {
                FluentButton'' {
                    IconStart(if this.Value then this.CheckedIcon else this.UncheckedIcon)
                    style' "height: 20px;"
                    title' this.Title
                    OnClick(fun _ ->
                        let value = not this.Value
                        this.Value <- value
                        this.StateHasChanged()
                        this.OnValueChanged.InvokeAsync value |> ignore)
                }
            }

    let createToggleIconButton
        (value: bool)
        (title: string)
        (checkedIcon: Icon)
        (uncheckedIcon: Icon)
        (onValueChanged: bool -> unit)
        =
        html.blazor<ToggleIconButton> (
            ComponentAttrBuilder<ToggleIconButton>()
                .Add((fun x -> x.Value), value)
                .Add((fun x -> x.Title), title)
                .Add((fun x -> x.CheckedIcon), checkedIcon)
                .Add((fun x -> x.UncheckedIcon), uncheckedIcon)
                .Add((fun x -> x.OnValueChanged), EventCallback<bool>(null, Action<bool> onValueChanged))
        )

    type NextPreviousNavigation(store: IShareStore, jsRuntime: IJSRuntime) =
        let getItem navigation =
            match store.FeedItems.Value, store.SelectedChannelItem.Value with
            | LoadedFeedItemsList items, Selected selected ->
                PageUtilities.getNextItem(items, selected) |> navigation
            | _ -> None

        member _.MoveToNext =
            match getItem (fun selected -> selected) with
            | Some item ->
                store.SelectedChannelItem.Publish(Selected item)
                jsRuntime.InvokeAsync "ScrollToSelectedItem" |> ignore
            | None -> ()

        member _.MoveToPrevious =
            match store.FeedItems.Value, store.SelectedChannelItem.Value with
            | LoadedFeedItemsList items, Selected selected ->
                match PageUtilities.getPreviousItem(items, selected) with
                | Some item ->
                    store.SelectedChannelItem.Publish(Selected item)
                    jsRuntime.InvokeAsync "ScrollToSelectedItem" |> ignore
                | None -> ()
            | _ -> ()

        member _.IsNextDisabled =
            match store.FeedItems.Value, store.SelectedChannelItem.Value with
            | LoadedFeedItemsList items, Selected selected -> PageUtilities.getNextItem(items, selected).IsNone
            | _ -> true

        member _.IsPreviousDisabled =
            match store.FeedItems.Value, store.SelectedChannelItem.Value with
            | LoadedFeedItemsList items, Selected selected -> PageUtilities.getPreviousItem(items, selected).IsNone
            | _ -> true

    type CategoriesPanel() =
        inherit FunComponent()
        [<Parameter>] member val Content = Unchecked.defaultof<Category list> with get, set
        interface IDialogContentComponent<Category list> with
            member this.Content = this.Content
            member this.Content with set value = this.Content <- value
        [<CascadingParameter>] member val Dialog = Unchecked.defaultof<FluentDialog> with get, set
        override this.Render() : NodeRenderFragment =
            adapt {
                FluentDialogHeader'' { title' this.Dialog.Instance.Parameters.Title; ShowDismiss true }
                FluentDialogBody'' {
                    FluentNavMenu'' {
                        Width 200
                        this.Content
                        |> List.map (fun category ->
                            FluentNavLink'' {
                                Href $"/category/{category.Id}"
                                Match Microsoft.AspNetCore.Components.Routing.NavLinkMatch.Prefix
                                Icon(Icons.Regular.Size20.Bookmark())
                                Tooltip category.Name
                                category.Name
                            })
                    }
                }
            }
