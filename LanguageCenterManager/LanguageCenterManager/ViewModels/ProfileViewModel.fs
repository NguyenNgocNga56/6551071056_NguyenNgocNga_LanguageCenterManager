namespace LanguageCenterManager.ViewModels

open LanguageCenterManager.Models
open LanguageCenterManager.Services

type ProfileViewModel(currentUser: UserAccount, onUserUpdated: UserAccount -> unit) as this =
    inherit ViewModelBase()

    let mutable fullName = currentUser.FullName
    let mutable email = currentUser.Email
    let mutable phone = currentUser.Phone
    let mutable oldPassword = ""
    let mutable newPassword = ""
    let mutable confirmPassword = ""
    let mutable statusMessage = ""
    let mutable isErrorStatus = false

    member _.Username = currentUser.Username
    member _.RoleDisplay = currentUser.RoleDisplay

    member _.FullName
        with get () = fullName
        and set v = this.SetProperty(&fullName, v) |> ignore

    member _.Email
        with get () = email
        and set v = this.SetProperty(&email, v) |> ignore

    member _.Phone
        with get () = phone
        and set v = this.SetProperty(&phone, v) |> ignore

    member _.OldPassword
        with get () = oldPassword
        and set v = this.SetProperty(&oldPassword, v) |> ignore

    member _.NewPassword
        with get () = newPassword
        and set v = this.SetProperty(&newPassword, v) |> ignore

    member _.ConfirmPassword
        with get () = confirmPassword
        and set v = this.SetProperty(&confirmPassword, v) |> ignore

    member _.StatusMessage = statusMessage
    member _.IsErrorStatus = isErrorStatus
    member _.IsSuccessStatus = not isErrorStatus && not (System.String.IsNullOrEmpty statusMessage)
    member _.HasStatus = not (System.String.IsNullOrEmpty statusMessage)

    member _.SaveProfileCommand =
        ActionCommand(fun _ ->
            match BusinessService.updatePersonalProfile currentUser.Id fullName email phone with
            | Ok updated ->
                onUserUpdated updated
                this.SetStatus(&statusMessage, &isErrorStatus, "Cập nhật thông tin cá nhân thành công!", false)
            | Error err ->
                this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.ChangePasswordCommand =
        ActionCommand(fun _ ->
            if newPassword <> confirmPassword then
                this.SetStatus(&statusMessage, &isErrorStatus, "Mật khẩu xác nhận không khớp.", true)
            else
                match BusinessService.changePassword currentUser.Id oldPassword newPassword with
                | Ok msg ->
                    this.OldPassword <- ""
                    this.NewPassword <- ""
                    this.ConfirmPassword <- ""
                    this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err ->
                    this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )
