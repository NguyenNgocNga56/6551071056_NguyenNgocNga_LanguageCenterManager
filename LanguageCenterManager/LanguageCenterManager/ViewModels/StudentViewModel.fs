namespace LanguageCenterManager.ViewModels

open System.Collections.ObjectModel
open LanguageCenterManager.Models
open LanguageCenterManager.Services

type StudentViewModel(currentUser: UserAccount) as this =
    inherit ViewModelBase()

    let myEnrollments = ObservableCollection<Enrollment>()
    let myAttendances = ObservableCollection<AttendanceRecord>()
    let myReceipts = ObservableCollection<PaymentReceipt>()
    let openClasses = ObservableCollection<ClassInfo>()
    let myRequests = ObservableCollection<TransferRequest>()
    let mySessions = ObservableCollection<ClassSession>()

    let mutable selectedOpenClass = Unchecked.defaultof<ClassInfo>
    let mutable selectedFromEnrollment = Unchecked.defaultof<Enrollment>
    let mutable selectedTargetClass = Unchecked.defaultof<ClassInfo>
    let mutable requestType = "Chuyển lớp"
    let mutable requestReason = ""

    let mutable statusMessage = ""
    let mutable isErrorStatus = false
    let mutable activeSection = "study"

    let loadAll () =
        myEnrollments.Clear()
        myAttendances.Clear()
        myReceipts.Clear()
        openClasses.Clear()
        myRequests.Clear()
        mySessions.Clear()

        for c in BusinessService.getClasses() |> List.filter (fun x -> x.Status <> ClassStatus.Completed) do
            openClasses.Add(c)

        match currentUser.LinkedStudentId with
        | Some sid ->
            for e in BusinessService.getEnrollmentsForStudent sid do myEnrollments.Add(e)
            for a in BusinessService.getAttendanceHistoryForStudent sid do myAttendances.Add(a)
            for p in BusinessService.getReceiptsForStudent sid do myReceipts.Add(p)
            for r in BusinessService.getTransferRequests() |> List.filter (fun x -> x.StudentId = sid) do myRequests.Add(r)
            for cs in BusinessService.getSessionsForStudent sid do mySessions.Add(cs)
        | None -> ()

        if openClasses.Count > 0 then this.SelectedOpenClass <- openClasses.[0]
        if myEnrollments.Count > 0 then this.SelectedFromEnrollment <- myEnrollments.[0]

    do loadAll()

    override _.SetSection(sectionKey: string) =
        this.ActiveSection <- sectionKey

    member _.ActiveSection
        with get () = activeSection
        and set v =
            this.SetProperty(&activeSection, v) |> ignore
            this.OnPropertyChanged("IsStudySection")
            this.OnPropertyChanged("IsTuitionSection")
            this.OnPropertyChanged("IsScheduleSection")

    member _.IsStudySection = activeSection = "study"
    member _.IsTuitionSection = activeSection = "tuition"
    member _.IsScheduleSection = activeSection = "schedule"

    member _.MyEnrollments = myEnrollments
    member _.MyAttendances = myAttendances
    member _.MyReceipts = myReceipts
    member _.OpenClasses = openClasses
    member _.MyRequests = myRequests
    member _.MySessions = mySessions
    member _.RequestTypes = [| "Chuyển lớp"; "Bảo lưu" |]

    member _.SelectedOpenClass with get () = selectedOpenClass and set v = this.SetProperty(&selectedOpenClass, v) |> ignore
    member _.SelectedFromEnrollment with get () = selectedFromEnrollment and set v = this.SetProperty(&selectedFromEnrollment, v) |> ignore
    member _.SelectedTargetClass with get () = selectedTargetClass and set v = this.SetProperty(&selectedTargetClass, v) |> ignore
    member _.RequestType with get () = requestType and set v = this.SetProperty(&requestType, v) |> ignore
    member _.RequestReason with get () = requestReason and set v = this.SetProperty(&requestReason, v) |> ignore

    member _.StatusMessage = statusMessage
    member _.IsErrorStatus = isErrorStatus
    member _.IsSuccessStatus = not isErrorStatus && not (System.String.IsNullOrEmpty statusMessage)
    member _.HasStatus = not (System.String.IsNullOrEmpty statusMessage)

    member _.RegisterClassCommand =
        ActionCommand(fun _ ->
            match currentUser.LinkedStudentId with
            | None -> this.SetStatus(&statusMessage, &isErrorStatus, "Tài khoản chưa liên kết hồ sơ Học viên.", true)
            | Some sid ->
                if obj.ReferenceEquals(selectedOpenClass, null) then
                    this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn lớp học muốn đăng ký.", true)
                else
                    match BusinessService.enrollStudent sid selectedOpenClass.Id 0m currentUser.Username with
                    | Ok msg -> loadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                    | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.SubmitRequestCommand =
        ActionCommand(fun _ ->
            match currentUser.LinkedStudentId with
            | None -> this.SetStatus(&statusMessage, &isErrorStatus, "Tài khoản chưa liên kết hồ sơ Học viên.", true)
            | Some sid ->
                if obj.ReferenceEquals(selectedFromEnrollment, null) then
                    this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn lớp đang học.", true)
                else
                    let targetOpt =
                        if requestType = "Chuyển lớp" && not (obj.ReferenceEquals(selectedTargetClass, null)) then
                            Some selectedTargetClass.Id
                        else None
                    match BusinessService.createTransferRequest sid selectedFromEnrollment.Id requestType targetOpt requestReason currentUser.Username with
                    | Ok msg -> this.RequestReason <- ""; loadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                    | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.RefreshCommand =
        ActionCommand(fun _ -> loadAll(); this.SetStatus(&statusMessage, &isErrorStatus, "Đã làm mới dữ liệu học tập.", false))
