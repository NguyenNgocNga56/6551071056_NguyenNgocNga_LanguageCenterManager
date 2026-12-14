namespace LanguageCenterManager.ViewModels

open System
open System.Collections.ObjectModel
open CommunityToolkit.Mvvm.ComponentModel
open LanguageCenterManager.Models
open LanguageCenterManager.Services

type EditableAttendanceRow(recItem: AttendanceRecord) =
    inherit ObservableObject()
    let mutable status = recItem.Status
    let mutable note = recItem.Note

    member _.EnrollmentId = recItem.EnrollmentId
    member _.StudentId = recItem.StudentId
    member _.StudentCode = recItem.StudentCode
    member _.StudentName = recItem.StudentName
    member _.ClassId = recItem.ClassId
    member _.Status with get () = status and set v = base.SetProperty(&status, v) |> ignore
    member _.Note with get () = note and set v = base.SetProperty(&note, v) |> ignore

    member this.ToRecord(sessionNumber: int, sessionDate: string) : AttendanceRecord = {
        Id = recItem.Id
        EnrollmentId = this.EnrollmentId
        StudentId = this.StudentId
        StudentCode = this.StudentCode
        StudentName = this.StudentName
        ClassId = this.ClassId
        SessionDate = sessionDate
        SessionNumber = sessionNumber
        Status = this.Status
        Note = this.Note
    }

type TeacherViewModel(currentUser: UserAccount) as this =
    inherit ViewModelBase()

    let myClasses = ObservableCollection<ClassInfo>()
    let classEnrollments = ObservableCollection<Enrollment>()
    let attendanceRows = ObservableCollection<EditableAttendanceRow>()
    let classSessions = ObservableCollection<ClassSession>()
    let weeklySessions = ObservableCollection<ClassSession>()

    let mutable selectedClass = Unchecked.defaultof<ClassInfo>
    let mutable selectedEnrollment = Unchecked.defaultof<Enrollment>
    let mutable selectedClassSession = Unchecked.defaultof<ClassSession>

    let mutable sessionNumber = 1
    let mutable sessionDate = DateTimeOffset(DateTime.Today)
    let mutable isClassLocked = false
    let mutable isClassUnlockedNotice = false

    // Grade inputs (strings or nullable floats for clean binding)
    let mutable midtermStr = ""
    let mutable finalExamStr = ""
    let mutable listeningStr = ""
    let mutable speakingStr = ""
    let mutable readingStr = ""
    let mutable writingStr = ""
    let mutable teacherComment = ""

    let mutable statusMessage = ""
    let mutable isErrorStatus = false
    let mutable activeSection = "attendance"

    let loadAttendance () =
        attendanceRows.Clear()
        if not (obj.ReferenceEquals(selectedClass, null)) then
            let dtStr = sessionDate.DateTime.ToString("yyyy-MM-dd")
            for a in BusinessService.getAttendanceForClassSession selectedClass.Id sessionNumber dtStr do
                attendanceRows.Add(EditableAttendanceRow(a))

    let loadClassDetails () =
        classEnrollments.Clear()
        classSessions.Clear()
        if not (obj.ReferenceEquals(selectedClass, null)) then
            this.IsClassLocked <- (selectedClass.Status = ClassStatus.Completed && not selectedClass.IsUnlockedForEdit)
            this.IsClassUnlockedNotice <- (selectedClass.Status = ClassStatus.Completed && selectedClass.IsUnlockedForEdit)
            for e in BusinessService.getEnrollmentsByClass selectedClass.Id do
                classEnrollments.Add(e)
            for cs in BusinessService.getClassSessions selectedClass.Id do
                classSessions.Add(cs)
            loadAttendance()
        else
            this.IsClassLocked <- false
            this.IsClassUnlockedNotice <- false
            attendanceRows.Clear()

    let loadClasses () =
        myClasses.Clear()
        weeklySessions.Clear()
        match currentUser.LinkedTeacherId with
        | Some tid ->
            for c in BusinessService.getClassesForTeacher tid do
                myClasses.Add(c)
            for ws in BusinessService.getSessionsForTeacher tid do
                weeklySessions.Add(ws)
            if myClasses.Count > 0 then
                this.SelectedClass <- myClasses.[0]
        | None -> ()

    let parseOptFloat (s: string) : Result<float option, string> =
        if String.IsNullOrWhiteSpace(s) then Ok None
        else
            match Double.TryParse(s.Trim().Replace(',', '.')) with
            | true, v -> Ok (Some v)
            | false, _ -> Error (sprintf "Giá trị điểm '%s' không hợp lệ." s)

    do loadClasses()

    override _.SetSection(sectionKey: string) =
        this.ActiveSection <- sectionKey

    member _.ActiveSection
        with get () = activeSection
        and set v =
            this.SetProperty(&activeSection, v) |> ignore
            this.OnPropertyChanged("IsAttendanceSection")
            this.OnPropertyChanged("IsGradingSection")
            this.OnPropertyChanged("IsScheduleSection")

    member _.IsAttendanceSection = activeSection = "attendance"
    member _.IsGradingSection = activeSection = "grading"
    member _.IsScheduleSection = activeSection = "schedule"

    member _.MyClasses = myClasses
    member _.ClassEnrollments = classEnrollments
    member _.AttendanceRows = attendanceRows
    member _.ClassSessions = classSessions
    member _.WeeklySessions = weeklySessions
    member _.AttendanceStatuses = AttendanceStatus.all |> Array.ofList

    member _.SelectedClassSession
        with get () = selectedClassSession
        and set v =
            this.SetProperty(&selectedClassSession, v) |> ignore
            if not (obj.ReferenceEquals(v, null)) then
                this.SessionNumber <- v.SessionNumber
                match DateTime.TryParse(v.SessionDate) with
                | true, d -> this.SessionDate <- DateTimeOffset(d)
                | _ -> ()

    member _.IsClassUnlockedNotice
        with get () = isClassUnlockedNotice
        and set v = this.SetProperty(&isClassUnlockedNotice, v) |> ignore

    member _.IsClassLocked
        with get () = isClassLocked
        and set v =
            this.SetProperty(&isClassLocked, v) |> ignore
            this.OnPropertyChanged("IsClassEditable")

    member _.IsClassEditable = not isClassLocked

    member _.SelectedClass
        with get () = selectedClass
        and set v =
            this.SetProperty(&selectedClass, v) |> ignore
            loadClassDetails()

    member _.SelectedEnrollment
        with get () = selectedEnrollment
        and set v =
            this.SetProperty(&selectedEnrollment, v) |> ignore
            if not (obj.ReferenceEquals(v, null)) then
                let fmt (o: float option) = match o with Some x -> x.ToString("0.##") | None -> ""
                this.MidtermStr <- fmt v.MidtermScore
                this.FinalExamStr <- fmt v.FinalExamScore
                this.ListeningStr <- fmt v.ListeningScore
                this.SpeakingStr <- fmt v.SpeakingScore
                this.ReadingStr <- fmt v.ReadingScore
                this.WritingStr <- fmt v.WritingScore
                this.TeacherComment <- v.TeacherComment

    member _.SessionNumber
        with get () = sessionNumber
        and set v =
            this.SetProperty(&sessionNumber, max 1 v) |> ignore
            loadAttendance()

    member _.SessionDate
        with get () = sessionDate
        and set v =
            this.SetProperty(&sessionDate, v) |> ignore
            loadAttendance()

    member _.MidtermStr with get () = midtermStr and set v = this.SetProperty(&midtermStr, v) |> ignore
    member _.FinalExamStr with get () = finalExamStr and set v = this.SetProperty(&finalExamStr, v) |> ignore
    member _.ListeningStr with get () = listeningStr and set v = this.SetProperty(&listeningStr, v) |> ignore
    member _.SpeakingStr with get () = speakingStr and set v = this.SetProperty(&speakingStr, v) |> ignore
    member _.ReadingStr with get () = readingStr and set v = this.SetProperty(&readingStr, v) |> ignore
    member _.WritingStr with get () = writingStr and set v = this.SetProperty(&writingStr, v) |> ignore
    member _.TeacherComment with get () = teacherComment and set v = this.SetProperty(&teacherComment, v) |> ignore

    member _.StatusMessage = statusMessage
    member _.IsErrorStatus = isErrorStatus
    member _.IsSuccessStatus = not isErrorStatus && not (System.String.IsNullOrEmpty statusMessage)
    member _.HasStatus = not (System.String.IsNullOrEmpty statusMessage)

    member _.SaveAttendanceCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedClass, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn lớp học.", true)
            else
                let dtStr = sessionDate.DateTime.ToString("yyyy-MM-dd")
                let recs = attendanceRows |> Seq.map (fun r -> r.ToRecord(sessionNumber, dtStr)) |> Seq.toList
                match BusinessService.saveAttendanceBatch selectedClass.Id sessionNumber dtStr recs currentUser.Username currentUser.Role with
                | Ok msg ->
                    loadClassDetails()
                    this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err ->
                    this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.SaveGradesCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedEnrollment, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn học viên trong bảng điểm.", true)
            else
                match parseOptFloat midtermStr, parseOptFloat finalExamStr, parseOptFloat listeningStr, parseOptFloat speakingStr, parseOptFloat readingStr, parseOptFloat writingStr with
                | Ok m, Ok f, Ok l, Ok s, Ok r, Ok w ->
                    match BusinessService.saveGrades selectedEnrollment.Id m f l s r w teacherComment currentUser.Username currentUser.Role with
                    | Ok updated ->
                        let savedId = updated.Id
                        loadClassDetails()
                        let reselect = classEnrollments |> Seq.tryFind (fun x -> x.Id = savedId)
                        match reselect with Some x -> this.SelectedEnrollment <- x | None -> ()
                        this.SetStatus(&statusMessage, &isErrorStatus, sprintf "Đã lưu điểm cho %s! Tổng kết: %s (%s)" updated.StudentName updated.FinalScoreDisplay updated.ResultDisplay, false)
                    | Error err ->
                        this.SetStatus(&statusMessage, &isErrorStatus, err, true)
                | Error e, _, _, _, _, _
                | _, Error e, _, _, _, _
                | _, _, Error e, _, _, _
                | _, _, _, Error e, _, _
                | _, _, _, _, Error e, _
                | _, _, _, _, _, Error e ->
                    this.SetStatus(&statusMessage, &isErrorStatus, e, true)
        )

    member _.RefreshCommand =
        ActionCommand(fun _ -> loadClasses(); this.SetStatus(&statusMessage, &isErrorStatus, "Đã làm mới dữ liệu giảng dạy.", false))
