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
    open FeedViewer.UI.Components.UiComponents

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
                                OnClick(fun _ -> this.DialogInstance.CloseAsync this.Content |> ignore)
                                string (this.Content.Localizer["Save"])
                            }

                            FluentButton'' {
                                Appearance ButtonAppearance.Default
                                OnClick(fun _ -> this.DialogInstance.CancelAsync() |> ignore)
                                string (this.Content.Localizer["Cancel"])
                            }
                        }
                    )

                    childContent (
                        fragment {
                            FluentTextInput'' {
                                label (string (this.Content.Localizer["FolderName"]))
                                value this.Content.Data.Name
                                style' "width: 100%;"
                                immediate true

                                valueChanged (fun (x: string) ->
                                    this.Content.Data.Name <- x
                                    this.StateHasChanged())
                            }
                        }
                    )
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
                                OnClick(fun _ -> this.DialogInstance.CloseAsync this.Content |> ignore)
                                string (this.Content.Localizer["Save"])
                            }

                            FluentButton'' {
                                Appearance ButtonAppearance.Default
                                OnClick(fun _ -> this.DialogInstance.CancelAsync() |> ignore)
                                string (this.Content.Localizer["Cancel"])
                            }
                        }
                    )

                    childContent (
                        fragment {
                            FluentStack'' {
                                Orientation Orientation.Vertical

                                FluentTextInput'' {
                                    label (string (this.Content.Localizer["Url"]))
                                    style' "width: 100%;"
                                    value this.Content.Data.Channel.Url
                                    readOnly true
                                }

                                FluentStack'' {
                                    Orientation Orientation.Horizontal
                                    VerticalAlignment VerticalAlignment.Center
                                    HorizontalGap "var(--spacingHorizontalS)"

                                    FluentTextInput'' {
                                        label (string (this.Content.Localizer["Title"]))
                                        style' "width: 50%;"
                                        value this.Content.Data.Channel.Title
                                        immediate true

                                        valueChanged (fun (x: string) ->
                                            this.Content.Data.Channel.Title <- x
                                            this.StateHasChanged())
                                    }

                                    FluentSelect''<ChannelGroup, int> {
                                        label' (string (this.Content.Localizer["Folder"]))
                                        style' "width: 50%;"
                                        Items this.Content.Data.Groups
                                        OptionValue(fun x -> if isNull (box x) then 0 else x.Id)
                                        OptionText(fun x -> if isNull (box x) then "" else x.Name)
                                        Value(this.Content.Data.Channel.GroupId |> Option.defaultValue 0)

                                        ValueChanged(fun (id: int) ->
                                            let newGroupId =
                                                match id with
                                                | 0 -> None
                                                | _ -> Some id

                                            this.Content.Data.Channel.GroupId <- newGroupId)
                                    }
                                }
                            }
                        }
                    )
                }
            }

    type AddFeedDialog() =
        inherit FunComponent()

        let isUrlValid (input: string) =
            if String.IsNullOrWhiteSpace input then
                false
            else
                match System.Uri.TryCreate(input, UriKind.Absolute) with
                | true, uri -> uri.Scheme = "http" || uri.Scheme = "https"
                | false, _ -> false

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
                                OnClick(fun _ -> this.DialogInstance.CloseAsync this.Content |> ignore)
                                string (this.Content.Localizer["Save"])
                            }

                            FluentButton'' {
                                Appearance ButtonAppearance.Default
                                OnClick(fun _ -> this.DialogInstance.CancelAsync() |> ignore)
                                string (this.Content.Localizer["Cancel"])
                            }
                        }
                    )

                    childContent (
                        FluentTextInput'' {
                            label (string (this.Content.Localizer["Url"]))
                            style' "width: 100%;"
                            value this.Content.Data
                            immediate true
                            textInputType TextInputType.Url

                            valueChanged (fun (x: string) ->
                                this.IsValid <- isUrlValid x
                                this.Content.Data <- x
                                this.StateHasChanged())
                        }
                    )
                }
            }
