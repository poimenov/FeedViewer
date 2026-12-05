namespace FeedViewer.UI.Dialogs

module Dialogs =
    open System
    open Microsoft.AspNetCore.Components
    open Microsoft.Extensions.Localization
    open Microsoft.FluentUI.AspNetCore.Components
    open Fun.Blazor
    open FeedViewer.Domain.Models
    open FeedViewer.Application
    open FeedViewer.Application.Types

    type DialogData<'T>(data: 'T, localizer: IStringLocalizer<SharedResources>) =
        member val Data = data with get, set
        member val Localizer = localizer with get, set

    type ChannelEdit(channel: Channel, groups: ChannelGroup list) =
        member val Channel = channel with get, set
        member val Groups = groups with get, set

    let createDialogOptions (title: string) (height: string) (data: obj) =
        let options = DialogOptions()
        options.Header.Title <- title
        options.Height <- height
        options.PreventDismissOnEscape <- true
        options.Data <- data
        options

    let private textInput
        (id: string)
        (value: string)
        (placeholder: string)
        (readOnly: bool)
        (onChanged: string -> unit)
        =
        html.blazor<FluentTextInput> (
            ComponentAttrBuilder<FluentTextInput>()
                .Add((fun x -> x.Id), id)
                .Add((fun x -> x.Value), value)
                .Add((fun x -> x.ValueChanged), EventCallback<string>(null, Action<string> onChanged))
                .Add((fun x -> x.Placeholder), placeholder)
                .Add((fun x -> x.ReadOnly), readOnly)
        )

    type FeedGroupDialog() =
        inherit FunComponent()

        [<CascadingParameter>]
        member val DialogInstance = Unchecked.defaultof<IDialogInstance> with get, set

        member private this.Content =
            this.DialogInstance.Options.Data :?> DialogData<ChannelGroup>

        override this.Render() =
            adapt {
                FluentDialogBody'' {
                    TitleTemplate this.DialogInstance.Options.Header.Title

                    ActionTemplate(
                        fragment {
                            FluentButton'' {
                                Appearance ButtonAppearance.Primary
                                disabled (String.IsNullOrWhiteSpace this.Content.Data.Name)
                                OnClick(fun _ -> this.DialogInstance.CloseAsync(this.Content) |> ignore)
                                string (this.Content.Localizer["Save"])
                            }

                            FluentButton'' {
                                Appearance ButtonAppearance.Default
                                OnClick(fun _ -> this.DialogInstance.CancelAsync() |> ignore)
                                string (this.Content.Localizer["Cancel"])
                            }
                        }
                    )

                    FluentStack'' {
                        Orientation Orientation.Horizontal
                        VerticalAlignment VerticalAlignment.Center
                        HorizontalGap "var(--spacingHorizontalS)"

                        label {
                            for' "folderName"
                            string (this.Content.Localizer["FolderName"])
                        }

                        textInput "folderName" this.Content.Data.Name "" false (fun value ->
                            this.Content.Data.Name <- value
                            this.StateHasChanged())
                    }
                }
            }

    type EditFeedDialog() =
        inherit FunComponent()

        [<CascadingParameter>]
        member val DialogInstance = Unchecked.defaultof<IDialogInstance> with get, set

        member private this.Content =
            this.DialogInstance.Options.Data :?> DialogData<ChannelEdit>

        override this.Render() =
            adapt {
                FluentDialogBody'' {
                    TitleTemplate this.DialogInstance.Options.Header.Title

                    ActionTemplate(
                        fragment {
                            FluentButton'' {
                                Appearance ButtonAppearance.Primary
                                disabled (String.IsNullOrWhiteSpace this.Content.Data.Channel.Title)
                                OnClick(fun _ -> this.DialogInstance.CloseAsync(this.Content) |> ignore)
                                string (this.Content.Localizer["Save"])
                            }

                            FluentButton'' {
                                Appearance ButtonAppearance.Default
                                OnClick(fun _ -> this.DialogInstance.CancelAsync() |> ignore)
                                string (this.Content.Localizer["Cancel"])
                            }
                        }
                    )

                    FluentStack'' {
                        Orientation Orientation.Horizontal
                        VerticalAlignment VerticalAlignment.Center
                        HorizontalGap "var(--spacingHorizontalS)"

                        label {
                            for' "title"
                            style' "width: 50px;"
                            string (this.Content.Localizer["Title"])
                        }

                        textInput "title" this.Content.Data.Channel.Title "" false (fun value ->
                            this.Content.Data.Channel.Title <- value
                            this.StateHasChanged())
                    }

                    FluentStack'' {
                        Orientation Orientation.Horizontal
                        VerticalAlignment VerticalAlignment.Center
                        HorizontalGap "var(--spacingHorizontalS)"

                        label {
                            for' "url"
                            style' "width: 50px;"
                            string (this.Content.Localizer["Url"])
                        }

                        textInput "url" this.Content.Data.Channel.Url "" true ignore
                    }
                }
            }

    type AddFeedDialog() =
        inherit FunComponent()

        [<CascadingParameter>]
        member val DialogInstance = Unchecked.defaultof<IDialogInstance> with get, set

        member private this.Content = this.DialogInstance.Options.Data :?> DialogData<string>

        member val IsValid = false with get, set

        override this.Render() =
            adapt {
                FluentDialogBody'' {
                    TitleTemplate this.DialogInstance.Options.Header.Title

                    ActionTemplate(
                        fragment {
                            FluentButton'' {
                                Appearance ButtonAppearance.Primary
                                disabled (not this.IsValid)
                                OnClick(fun _ -> this.DialogInstance.CloseAsync(this.Content) |> ignore)
                                string (this.Content.Localizer["Save"])
                            }

                            FluentButton'' {
                                Appearance ButtonAppearance.Default
                                OnClick(fun _ -> this.DialogInstance.CancelAsync() |> ignore)
                                string (this.Content.Localizer["Cancel"])
                            }
                        }
                    )

                    FluentStack'' {
                        Orientation Orientation.Horizontal
                        VerticalAlignment VerticalAlignment.Center
                        HorizontalGap "var(--spacingHorizontalS)"

                        label {
                            for' "url"
                            string (this.Content.Localizer["Url"])
                        }

                        textInput "url" this.Content.Data "" true ignore
                    }
                }
            }
