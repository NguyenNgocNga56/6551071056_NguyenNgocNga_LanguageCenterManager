namespace LanguageCenterManager.ViewModels

open System
open System.Collections.ObjectModel
open System.IO
open LanguageCenterManager.Data
open LanguageCenterManager.Models
open LanguageCenterManager.Services

type AdminViewModel(currentUser: UserAccount) as this =
    inherit ViewModelBase()

    let mutable allUsers: UserAccount list = []
    let mutable allLogs: AuditLogEntry list = []
    let users = ObservableCollection<UserAccount>()
    let auditLogs = ObservableCollection<AuditLogEntry>()
    let resetRequests = ObservableCollection<PasswordResetRequest>()
    let mutable selectedUser: UserAccount option = None
    let mutable selectedUserObj: UserAccount = Unchecked.defaultof<UserAccount>
    let mutable selectedAuditLog: AuditLogEntry = Unchecked.defaultof<AuditLogEntry>
    let mutable selectedResetRequest: PasswordResetRequest = Unchecked.defaultof<PasswordResetRequest>

    let mutable activeSection = "users"
    let mutable searchText = ""
    let mutable isCreatePanelOpen = false

    // New user fields
    let mutable newUsername = ""
    let mutable newPassword = "123456"
    let mutable newFullName = ""
    let mutable newEmail = ""
    let mutable newPhone = ""
    let mutable newRole = Roles.Manager

    // Config fields
    let mutable centerName = ""
    let mutable address = ""
    let mutable phone = ""
    let mutable defaultMaxStudents = 15
    let mutable passingScore = 5.0
    let mutable maxAbsentPercent = 20.0
    let mutable logoPath = ""

    let backupDir = Path.Combine(AppContext.BaseDirectory, "backups")
    let mutable backupFolder = Path.Combine(AppContext.BaseDirectory, "backups")

    let mutable statusMessage = ""
    let mutable isErrorStatus = false

    let applyFilter () =
        let q = if String.IsNullOrWhiteSpace searchText then "" else searchText.Trim().ToLowerInvariant()
        users.Clear()
        for u in allUsers do
            if q = "" || u.Username.ToLowerInvariant().Contains(q) || u.FullName.ToLowerInvariant().Contains(q) || u.RoleDisplay.ToLowerInvariant().Contains(q) then
                users.Add(u)
        auditLogs.Clear()
        for l in allLogs do
            if q = "" || l.Username.ToLowerInvariant().Contains(q) || l.Action.ToLowerInvariant().Contains(q) || l.Details.ToLowerInvariant().Contains(q) then
                auditLogs.Add(l)

    let loadAll () =
        allUsers <- BusinessService.getAllUsers()
        allLogs <- BusinessService.getAuditLogs()
        applyFilter()
        resetRequests.Clear()
        for rr in BusinessService.getPasswordResetRequests() do resetRequests.Add(rr)
        let cfg = BusinessService.getSystemConfig()
        this.CenterName <- cfg.CenterName
        this.Address <- cfg.Address
        this.Phone <- cfg.Phone
        this.DefaultMaxStudents <- cfg.DefaultMaxStudents
        this.PassingScore <- cfg.PassingScore
        this.MaxAbsentPercent <- cfg.MaxAbsentPercent
        this.LogoPath <- cfg.LogoPath

    do
        if not (Directory.Exists backupDir) then Directory.CreateDirectory(backupDir) |> ignore
        loadAll()

    override _.SetSection(sectionKey: string) =
        this.ActiveSection <- sectionKey

    member _.ActiveSection
        with get () = activeSection
        and set v =
            this.SetProperty(&activeSection, v) |> ignore
            this.OnPropertyChanged("IsUsersSection")
            this.OnPropertyChanged("IsLogsSection")
            this.OnPropertyChanged("IsConfigSection")

    member _.IsUsersSection = activeSection = "users"
    member _.IsLogsSection = activeSection = "logs"
    member _.IsConfigSection = activeSection = "config"

    member _.SearchText
        with get () = searchText
        and set v =
            this.SetProperty(&searchText, v) |> ignore
            applyFilter()

    member _.IsCreatePanelOpen
        with get () = isCreatePanelOpen
        and set v = this.SetProperty(&isCreatePanelOpen, v) |> ignore

    member _.ToggleCreatePanelCommand =
        ActionCommand(fun _ -> this.IsCreatePanelOpen <- not isCreatePanelOpen)

    member _.Users = users
    member _.AuditLogs = auditLogs
    member _.ResetRequests = resetRequests
    member _.RolesList = [| Roles.Admin; Roles.Manager; Roles.Teacher; Roles.Student |]

    member _.SelectedResetRequest with get () = selectedResetRequest and set v = this.SetProperty(&selectedResetRequest, v) |> ignore

    member _.SelectedUser
        with get () = selectedUserObj
        and set v =
            this.SetProperty(&selectedUserObj, v) |> ignore
            selectedUser <- if obj.ReferenceEquals(v, null) then None else Some v

    member _.SelectedAuditLog
        with get () = selectedAuditLog
        and set v =
            this.SetProperty(&selectedAuditLog, v) |> ignore
            this.OnPropertyChanged("HasSelectedAuditLog")

    member _.HasSelectedAuditLog = not (obj.ReferenceEquals(selectedAuditLog, null))

    member _.NewUsername with get () = newUsername and set v = this.SetProperty(&newUsername, v) |> ignore
    member _.NewPassword with get () = newPassword and set v = this.SetProperty(&newPassword, v) |> ignore
    member _.NewFullName with get () = newFullName and set v = this.SetProperty(&newFullName, v) |> ignore
    member _.NewEmail with get () = newEmail and set v = this.SetProperty(&newEmail, v) |> ignore
    member _.NewPhone with get () = newPhone and set v = this.SetProperty(&newPhone, v) |> ignore
    member _.NewRole with get () = newRole and set v = this.SetProperty(&newRole, v) |> ignore

    member _.CenterName with get () = centerName and set v = this.SetProperty(&centerName, v) |> ignore
    member _.Address with get () = address and set v = this.SetProperty(&address, v) |> ignore
    member _.Phone with get () = phone and set v = this.SetProperty(&phone, v) |> ignore
    member _.DefaultMaxStudents with get () = defaultMaxStudents and set v = this.SetProperty(&defaultMaxStudents, v) |> ignore
    member _.PassingScore with get () = passingScore and set v = this.SetProperty(&passingScore, v) |> ignore
    member _.MaxAbsentPercent with get () = maxAbsentPercent and set v = this.SetProperty(&maxAbsentPercent, v) |> ignore
    member _.LogoPath with get () = logoPath and set v = this.SetProperty(&logoPath, v) |> ignore
    member _.BackupFolder with get () = backupFolder and set v = this.SetProperty(&backupFolder, v) |> ignore

    member _.StatusMessage = statusMessage
    member _.IsErrorStatus = isErrorStatus
    member _.IsSuccessStatus = not isErrorStatus && not (String.IsNullOrEmpty statusMessage)
    member _.HasStatus = not (String.IsNullOrEmpty statusMessage)

    member _.CreateUserCommand =
        ActionCommand(fun _ ->
            match BusinessService.createUser newUsername newPassword newFullName newEmail newPhone newRole currentUser.Username with
            | Ok msg ->
                this.NewUsername <- ""
                this.NewFullName <- ""
                this.NewEmail <- ""
                this.NewPhone <- ""
                this.IsCreatePanelOpen <- false
                loadAll()
                this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
            | Error err ->
                this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.ToggleLockCommand =
        ActionCommand(fun _ ->
            match selectedUser with
            | None -> this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn một tài khoản trong bảng.", true)
            | Some u ->
                match BusinessService.toggleUserLock u.Id currentUser.Username with
                | Ok msg -> loadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.ResetPasswordCommand =
        ActionCommand(fun _ ->
            match selectedUser with
            | None -> this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn một tài khoản.", true)
            | Some u ->
                match BusinessService.resetUserPassword u.Id "123456" currentUser.Username with
                | Ok msg -> loadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.PickLogoCommand =
        ActionCommand(fun _ ->
            async {
                let! pathOpt = FilePickerService.pickOpenFileAsync "Chọn Logo Trung tâm" "Ảnh Logo" [ "*.png"; "*.jpg"; "*.jpeg" ]
                match pathOpt with
                | Some p -> this.LogoPath <- p
                | None -> ()
            } |> Async.StartImmediate
        )

    member _.SaveConfigCommand =
        ActionCommand(fun _ ->
            let cfg = {
                Id = 1
                CenterName = centerName
                Address = address
                Phone = phone
                DefaultMaxStudents = defaultMaxStudents
                PassingScore = passingScore
                MaxAbsentPercent = maxAbsentPercent
                LogoPath = logoPath
            }
            match BusinessService.saveSystemConfig cfg currentUser.Username with
            | Ok msg -> loadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
            | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.ApproveResetRequestCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedResetRequest, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn yêu cầu cần duyệt.", true)
            else
                match BusinessService.processPasswordResetRequest selectedResetRequest.Id true currentUser.Username with
                | Ok msg -> loadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.RejectResetRequestCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedResetRequest, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn yêu cầu cần từ chối.", true)
            else
                match BusinessService.processPasswordResetRequest selectedResetRequest.Id false currentUser.Username with
                | Ok msg -> loadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.ExportXmlCommand =
        ActionCommand(fun _ ->
            async {
                let defaultName = sprintf "SaoLuuDuLieu_%s.xml" (DateTime.Now.ToString("yyyyMMdd_HHmmss"))
                let! pathOpt = FilePickerService.pickSaveFileAsync "Lưu file Sao lưu XML" defaultName "XML Files" [ "*.xml" ]
                match pathOpt with
                | None -> ()
                | Some filePath ->
                    match ExportService.exportFullDatabaseToXml filePath with
                    | Ok msg ->
                        BusinessService.logAudit currentUser.Username Roles.Admin "XUẤT XML" "Database" "XML" msg
                        loadAll()
                        this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                    | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
            } |> Async.StartImmediate
        )

    member _.ExportPdfCommand =
        ActionCommand(fun _ ->
            async {
                let defaultName = sprintf "SaoLuuDuLieu_%s.pdf" (DateTime.Now.ToString("yyyyMMdd_HHmmss"))
                let! pathOpt = FilePickerService.pickSaveFileAsync "Lưu Báo cáo PDF" defaultName "PDF Files" [ "*.pdf" ]
                match pathOpt with
                | None -> ()
                | Some filePath ->
                    let cfg = BusinessService.getSystemConfig()
                    let courses = BusinessService.getCourses true
                    let classes = BusinessService.getClasses()
                    let enrollments = BusinessService.getEnrollments()
                    let logs = BusinessService.getAuditLogs()
                    match ExportService.exportFullDatabaseToPdf cfg courses classes enrollments logs filePath with
                    | Ok msg ->
                        BusinessService.logAudit currentUser.Username Roles.Admin "XUẤT PDF" "Database" "PDF" msg
                        loadAll()
                        FilePickerService.openWithDefaultApp filePath
                        this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                    | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
            } |> Async.StartImmediate
        )

    member _.BackupDbCommand =
        ActionCommand(fun _ ->
            async {
                let defaultName = sprintf "language_center_%s.db" (DateTime.Now.ToString("yyyyMMdd_HHmmss"))
                let! pathOpt = FilePickerService.pickSaveFileAsync "Sao lưu file SQLite (.db)" defaultName "SQLite Database" [ "*.db" ]
                match pathOpt with
                | None -> ()
                | Some filePath ->
                    match Database.backupDatabase filePath with
                    | Ok msg ->
                        BusinessService.logAudit currentUser.Username Roles.Admin "SAO LƯU .DB" "Database" "SQLite" msg
                        loadAll()
                        this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                    | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
            } |> Async.StartImmediate
        )

    member _.RestoreDbCommand =
        ActionCommand(fun _ ->
            async {
                let! pathOpt = FilePickerService.pickOpenFileAsync "Chọn file SQLite (.db) để phục hồi" "SQLite Database" [ "*.db" ]
                match pathOpt with
                | None -> ()
                | Some filePath ->
                    match Database.restoreDatabase filePath with
                    | Ok msg ->
                        BusinessService.logAudit currentUser.Username Roles.Admin "PHỤC HỒI .DB" "Database" "SQLite" msg
                        loadAll()
                        this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                    | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
            } |> Async.StartImmediate
        )

    member _.RefreshCommand =
        ActionCommand(fun _ -> loadAll(); this.SetStatus(&statusMessage, &isErrorStatus, "Đã làm mới dữ liệu.", false))
