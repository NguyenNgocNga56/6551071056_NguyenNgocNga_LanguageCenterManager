namespace LanguageCenterManager.ViewModels

open System
open System.Windows.Input
open CommunityToolkit.Mvvm.ComponentModel

type NavItem = {
    Key: string
    Title: string
    Icon: string
}

type ActionCommand(execute: obj -> unit, ?canExecute: obj -> bool) =
    let event = Event<EventHandler, EventArgs>()
    interface ICommand with
        member _.add_CanExecuteChanged(handler) = event.Publish.AddHandler(handler)
        member _.remove_CanExecuteChanged(handler) = event.Publish.RemoveHandler(handler)
        member _.CanExecute(param) =
            match canExecute with
            | Some f -> f param
            | None -> true
        member _.Execute(param) = execute param
    member _.RaiseCanExecuteChanged() = event.Trigger(null, EventArgs.Empty)

[<AbstractClass>]
type ViewModelBase() =
    inherit ObservableObject()

    abstract member SetSection: string -> unit
    default _.SetSection(_) = ()

    member this.SetStatus(target: byref<string>, isErrorTarget: byref<bool>, msg: string, isErr: bool) =
        this.SetProperty(&target, msg, "StatusMessage") |> ignore
        this.SetProperty(&isErrorTarget, isErr, "IsErrorStatus") |> ignore
        this.OnPropertyChanged("IsSuccessStatus")
        this.OnPropertyChanged("HasStatus")
