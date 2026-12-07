namespace FeedViewer.UI.Components

module UiComponents =
    open System
    open Microsoft.AspNetCore.Components
    open Microsoft.JSInterop
    open Microsoft.FluentUI.AspNetCore.Components
    open Fun.Blazor
    open Fun.Blazor.Operators
    open FSharp.Data.Adaptive
    open FeedViewer.Domain.Models
    open FeedViewer.Application
    open FeedViewer.Infrastructure.Services
    open FeedViewer.Application.Types
    open Microsoft.AspNetCore.Components.Web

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

        [<Parameter>]
        member val Value = false with get, set

        [<Parameter>]
        member val Title = "" with get, set

        [<Parameter>]
        member val CheckedIcon = Unchecked.defaultof<Icon> with get, set

        [<Parameter>]
        member val UncheckedIcon = Unchecked.defaultof<Icon> with get, set

        [<Parameter>]
        member val OnValueChanged = Unchecked.defaultof<EventCallback<bool>> with get, set

        override this.Render() =
            adapt {
                FluentButton'' {
                    Appearance ButtonAppearance.Transparent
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
            | LoadedFeedItemsList items, Selected selected -> PageUtilities.getNextItem (items, selected) |> navigation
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
                match PageUtilities.getPreviousItem (items, selected) with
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

        [<CascadingParameter>]
        member val DialogInstance = Unchecked.defaultof<IDialogInstance> with get, set

        member private this.Content = this.DialogInstance.Options.Data :?> Category list

        override this.Render() : NodeRenderFragment =
            adapt {
                FluentDialogBody'' {
                    TitleTemplate this.DialogInstance.Options.Header.Title
                    class' "navmenu"

                    FluentNav'' {
                        Width "100%"

                        this.Content
                        |> List.map (fun category ->
                            FluentNavItem'' {
                                Href $"/category/{category.Id}"
                                Match Microsoft.AspNetCore.Components.Routing.NavLinkMatch.Prefix
                                IconRest(Icons.Regular.Size20.Bookmark())
                                Tooltip category.Name
                                category.Name
                            })
                    }
                }
            }

    let inline private param (name: string) (value: 'T) =
        AttrRenderFragment(fun _ builder index ->
            builder.AddComponentParameter(index, name, box value)
            index + 1)

    type FluentTextInput'() =
        inherit ComponentBuilder<FluentTextInput>()

        [<CustomOperation("value")>]
        member inline _.value([<InlineIfLambda>] render: AttrRenderFragment, v: string) = render ==> param "Value" v

        [<CustomOperation("valueChanged")>]
        member inline _.valueChanged([<InlineIfLambda>] render: AttrRenderFragment, fn: string -> unit) =
            render ==> html.callback ("ValueChanged", fn)

        [<CustomOperation("placeholder")>]
        member inline _.placeholder([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "Placeholder" v

        [<CustomOperation("label")>]
        member inline _.label([<InlineIfLambda>] render: AttrRenderFragment, v: string) = render ==> param "Label" v

        [<CustomOperation("appearance")>]
        member inline _.appearance([<InlineIfLambda>] render: AttrRenderFragment, v: TextInputAppearance) =
            render ==> param "Appearance" v

        [<CustomOperation("disabled")>]
        member inline _.disabled([<InlineIfLambda>] render: AttrRenderFragment, v: bool) = render ==> param "Disabled" v

        [<CustomOperation("readOnly")>]
        member inline _.readOnly([<InlineIfLambda>] render: AttrRenderFragment, v: bool) = render ==> param "ReadOnly" v

        [<CustomOperation("textInputType")>]
        member inline _.appearance([<InlineIfLambda>] render: AttrRenderFragment, v: TextInputType) =
            render ==> param "TextInputType" v

        [<CustomOperation("style'")>]
        member inline _.style'([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "Style" v

        [<CustomOperation("class'")>]
        member inline _.class'([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "Class" v

        [<CustomOperation("onkeydown")>]
        member inline _.onkeydown([<InlineIfLambda>] render: AttrRenderFragment, fn: KeyboardEventArgs -> unit) =
            render ==> html.callback("onkeydown", fn)
            
        [<CustomOperation("minlength")>]
        member inline _.minlength([<InlineIfLambda>] render: AttrRenderFragment, v: int) =
            render ==> param "MinLength" v

        [<CustomOperation("maxlength")>]
        member inline _.maxlength([<InlineIfLambda>] render: AttrRenderFragment, v: int) =
            render ==> param "MaxLength" v            

        [<CustomOperation("immediate")>]
        member inline _.immediate([<InlineIfLambda>] render: AttrRenderFragment, v: bool) =
            render ==> param "Immediate" v            

    let FluentTextInput'' = FluentTextInput'()

    type FluentSelect'<'TOption, 'TValue>() =
        inherit ComponentBuilder<FluentSelect<'TOption, 'TValue>>()

        [<CustomOperation("style'")>]
        member inline _.style'([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "Style" v

        [<CustomOperation("class'")>]
        member inline _.class'([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "Class" v

        [<CustomOperation("label'")>]
        member inline _.label'([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "Label" v

        [<CustomOperation("Items")>]
        member inline _.Items([<InlineIfLambda>] render: AttrRenderFragment, items: seq<'TOption>) =
            render ==> param "Items" items

        [<CustomOperation("OptionValue")>]
        member inline _.OptionValue([<InlineIfLambda>] render: AttrRenderFragment, fn: 'TOption -> 'TValue) =
            render ==> param "OptionValue" (Func<'TOption, 'TValue>(fn))

        [<CustomOperation("OptionText")>]
        member inline _.OptionText([<InlineIfLambda>] render: AttrRenderFragment, fn: 'TOption -> string) =
            render ==> param "OptionText" (Func<'TOption, string>(fn))

        [<CustomOperation("Value")>]
        member inline _.Value([<InlineIfLambda>] render: AttrRenderFragment, v: 'TValue) =
            render ==> param "Value" v

        [<CustomOperation("ValueChanged")>]
        member inline _.ValueChanged([<InlineIfLambda>] render: AttrRenderFragment, fn: 'TValue -> unit) =
            render ==> html.callback("ValueChanged", fn)

        [<CustomOperation("Appearance")>]
        member inline _.Appearance([<InlineIfLambda>] render: AttrRenderFragment, v: ListAppearance) =
            render ==> param "Appearance" v

        [<CustomOperation("Disabled")>]
        member inline _.Disabled([<InlineIfLambda>] render: AttrRenderFragment, v: bool) =
            render ==> param "Disabled" (Nullable<bool>(v))

        [<CustomOperation("Width")>]
        member inline _.Width([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "Width" v

        [<CustomOperation("Height")>]
        member inline _.Height([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "Height" v

        [<CustomOperation("Label")>]
        member inline _.Label([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "Label" v

        [<CustomOperation("LabelPosition")>]
        member inline _.LabelPosition([<InlineIfLambda>] render: AttrRenderFragment, v: LabelPosition) =
            render ==> param "LabelPosition" (Nullable<LabelPosition>(v))

        [<CustomOperation("LabelWidth")>]
        member inline _.LabelWidth([<InlineIfLambda>] render: AttrRenderFragment, v: string) =
            render ==> param "LabelWidth" v



    let FluentSelect''<'TOption, 'TValue> = FluentSelect'<'TOption, 'TValue>()


