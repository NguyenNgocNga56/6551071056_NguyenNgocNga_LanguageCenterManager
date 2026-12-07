namespace LanguageCenterManager.ViewModels

open LanguageCenterManager.Models
open LanguageCenterManager.Services

type LoginViewModel(onLoginSuccess: UserAccount -> unit) as this =
    inherit ViewModelBase()

    let mutable username = ""
    let mutable password = ""
    let mutable errorMessage = ""

    member _.Username
        with get () = username
        and set v = this.SetProperty(&username, v) |> ignore

    member _.Password
        with get () = password
        and set v = this.SetProperty(&password, v) |> ignore

    member _.ErrorMessage
        with get () = errorMessage
        and set v = this.SetProperty(&errorMessage, v) |> ignore

    member _.LoginCommand =
        ActionCommand(fun _ ->
            this.ErrorMessage <- ""
            match BusinessService.login username password with
            | Ok user -> onLoginSuccess user
            | Error err -> this.ErrorMessage <- err
        )
