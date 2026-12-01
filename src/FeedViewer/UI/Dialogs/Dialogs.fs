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

    type FeedGroupDialog() =
        inherit FunComponent()
        [<Parameter>] member val Content = Unchecked.defaultof<DialogData<ChannelGroup>> with get, set
        interface IDialogContentComponent<DialogData<ChannelGroup>> with
            member this.Content = this.Content
            member this.Content with set value = this.Content <- value
        [<CascadingParameter>] member val Dialog = Unchecked.defaultof<FluentDialog> with get, set
        override this.Render() =
            adapt {
                FluentDialogHeader'' { title' this.Dialog.Instance.Parameters.Title; ShowDismiss true }
                FluentDialogBody'' {
                    FluentTextField'' {
                        label' (string (this.Content.Localizer["FolderName"]))
                        value this.Content.Data.Name
                        Immediate true
                        ValueChanged(fun value ->
                            this.Content.Data.Name <- value
                            this.StateHasChanged())
                    }
                }
                FluentDialogFooter'' {
                    FluentButton'' {
                        Appearance Appearance.Accent
                        disabled (String.IsNullOrWhiteSpace this.Content.Data.Name)
                        OnClick(fun _ -> task { this.Dialog.CloseAsync this.Content |> Async.AwaitTask |> ignore })
                        string (this.Content.Localizer["Save"])
                    }
                    FluentButton'' {
                        Appearance Appearance.Neutral
                        OnClick(fun _ -> task { this.Dialog.CancelAsync() |> Async.AwaitTask |> ignore })
                        string (this.Content.Localizer["Cancel"])
                    }
                }
            }

    type EditFeedDialog() =
        inherit FunComponent()

        [<Parameter>]
        member val Content = Unchecked.defaultof<DialogData<ChannelEdit>> with get, set

        interface IDialogContentComponent<DialogData<ChannelEdit>> with
            member this.Content = this.Content
            member this.Content
                with set (value) = this.Content <- value

        [<CascadingParameter>]
        member val Dialog = Unchecked.defaultof<FluentDialog> with get, set

        override this.Render() =
            adapt {
                FluentDialogHeader'' {
                    title' this.Dialog.Instance.Parameters.Title
                    ShowDismiss true
                }

                FluentDialogBody'' {
                    FluentTextField'' {
                        label' (string (this.Content.Localizer["Title"]))
                        value this.Content.Data.Channel.Title
                        Immediate true
                        ValueChanged(fun value ->
                            this.Content.Data.Channel.Title <- value
                            this.StateHasChanged())
                    }

                    FluentTextField'' {
                        label' "Url"
                        value this.Content.Data.Channel.Url
                        ReadOnly true
                    }
                }

                FluentDialogFooter'' {
                    FluentButton'' {
                        Appearance Appearance.Accent
                        disabled (String.IsNullOrWhiteSpace this.Content.Data.Channel.Title)
                        OnClick(fun _ -> task { this.Dialog.CloseAsync this.Content |> Async.AwaitTask |> ignore })
                        string (this.Content.Localizer["Save"])
                    }

                    FluentButton'' {
                        Appearance Appearance.Neutral
                        OnClick(fun _ -> task { this.Dialog.CancelAsync() |> Async.AwaitTask |> ignore })
                        string (this.Content.Localizer["Cancel"])
                    }
                }
            }

    type AddFeedDialog() =
        inherit FunComponent()

        [<Parameter>]
        member val Content = Unchecked.defaultof<DialogData<string>> with get, set

        interface IDialogContentComponent<DialogData<string>> with
            member this.Content = this.Content
            member this.Content
                with set (value) = this.Content <- value

        [<CascadingParameter>]
        member val Dialog = Unchecked.defaultof<FluentDialog> with get, set

        member val IsValid = false with get, set

        override this.Render() =
            adapt {
                FluentDialogHeader'' {
                    title' this.Dialog.Instance.Parameters.Title
                    ShowDismiss true
                }

                FluentDialogBody'' {
                    FluentTextField'' {
                        label' "URL"
                        value this.Content.Data
                        Immediate true
                        TextFieldType TextFieldType.Url
                        ValueChanged(fun value ->
                            this.Content.Data <- value
                            this.IsValid <- PageUtilities.isAbsoluteHttpUrl value
                            this.StateHasChanged())
                    }
                }

                FluentDialogFooter'' {
                    FluentButton'' {
                        Appearance Appearance.Accent
                        disabled (not this.IsValid)
                        OnClick(fun _ -> task { this.Dialog.CloseAsync this.Content |> Async.AwaitTask |> ignore })
                        string (this.Content.Localizer["Save"])
                    }

                    FluentButton'' {
                        Appearance Appearance.Neutral
                        OnClick(fun _ -> task { this.Dialog.CancelAsync() |> Async.AwaitTask |> ignore })
                        string (this.Content.Localizer["Cancel"])
                    }
                }
            }
