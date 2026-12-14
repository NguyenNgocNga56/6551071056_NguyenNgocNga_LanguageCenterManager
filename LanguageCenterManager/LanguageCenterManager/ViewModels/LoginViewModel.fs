namespace LanguageCenterManager.ViewModels

open LanguageCenterManager.Models
open LanguageCenterManager.Services

type LoginViewModel(onLoginSuccess: UserAccount -> unit) as this =
    inherit ViewModelBase()

    let mutable username = ""
    let mutable password = ""
    let mutable errorMessage = ""

    let mutable isForgotMode = false
    let mutable resetUsername = ""
    let mutable resetContactInfo = ""
    let mutable resetReason = ""
    let mutable resetSuccessMessage = ""

    member _.Username with get () = username and set v = this.SetProperty(&username, v) |> ignore
    member _.Password with get () = password and set v = this.SetProperty(&password, v) |> ignore
    member _.ErrorMessage with get () = errorMessage and set v = this.SetProperty(&errorMessage, v) |> ignore

    member _.IsForgotMode
        with get () = isForgotMode
        and set v =
            this.SetProperty(&isForgotMode, v) |> ignore
            this.OnPropertyChanged("IsLoginMode")

    member _.IsLoginMode = not isForgotMode
    member _.ResetUsername with get () = resetUsername and set v = this.SetProperty(&resetUsername, v) |> ignore
    member _.ResetContactInfo with get () = resetContactInfo and set v = this.SetProperty(&resetContactInfo, v) |> ignore
    member _.ResetReason with get () = resetReason and set v = this.SetProperty(&resetReason, v) |> ignore
    member _.ResetSuccessMessage with get () = resetSuccessMessage and set v = this.SetProperty(&resetSuccessMessage, v) |> ignore

    member _.LoginCommand =
        ActionCommand(fun _ ->
            this.ErrorMessage <- ""
            match BusinessService.login username password with
            | Ok user -> onLoginSuccess user
            | Error err -> this.ErrorMessage <- err
        )

    member _.ToggleForgotModeCommand =
        ActionCommand(fun _ ->
            this.ErrorMessage <- ""
            this.ResetSuccessMessage <- ""
            this.IsForgotMode <- not isForgotMode
        )

    member _.SubmitForgotCommand =
        ActionCommand(fun _ ->
            this.ErrorMessage <- ""
            this.ResetSuccessMessage <- ""
            match BusinessService.submitPasswordResetRequest resetUsername resetContactInfo resetReason with
            | Ok msg ->
                this.ResetUsername <- ""
                this.ResetContactInfo <- ""
                this.ResetReason <- ""
                this.ResetSuccessMessage <- msg
            | Error err ->
                this.ErrorMessage <- err
        )
