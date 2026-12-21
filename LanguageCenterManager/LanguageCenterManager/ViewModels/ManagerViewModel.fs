namespace LanguageCenterManager.ViewModels

open System
open System.Collections.ObjectModel
open System.IO
open LiveChartsCore
open LiveChartsCore.SkiaSharpView
open LanguageCenterManager.Models
open LanguageCenterManager.Services

type ManagerViewModel(currentUser: UserAccount) as this =
    inherit ViewModelBase()

    let mutable allClasses: ClassInfo list = []
    let mutable allEnrollments: Enrollment list = []
    let mutable allReceipts: PaymentReceipt list = []
    let mutable allTeachers: Teacher list = []
    let mutable allStudents: Student list = []

    let courses = ObservableCollection<Course>()
    let rooms = ObservableCollection<Room>()
    let shifts = ObservableCollection<Shift>()
    let teachers = ObservableCollection<Teacher>()
    let students = ObservableCollection<Student>()
    let classes = ObservableCollection<ClassInfo>()
    let enrollments = ObservableCollection<Enrollment>()
    let receipts = ObservableCollection<PaymentReceipt>()
    let transferRequests = ObservableCollection<TransferRequest>()
    let revenueRows = ObservableCollection<RevenueByCourseRow>()
    let payrollRows = ObservableCollection<TeacherPayrollRow>()
    let selectedClassSessions = ObservableCollection<ClassSession>()

    let mutable revenueSeries: ISeries[] = [||]
    let mutable xAxes: Axis[] = [||]
    let mutable passFailSeries: ISeries[] = [||]
    let mutable reportFromDate = DateTimeOffset(DateTime(2026, 1, 1))
    let mutable reportToDate = DateTimeOffset(DateTime.Today.AddYears(1))
    let mutable useDateFilter = false

    // Navigation & UI state
    let mutable activeSection = "dashboard"
    let mutable searchText = ""
    let mutable isCreateClassOpen = false
    let mutable isEnrollPanelOpen = true
    let mutable peopleSubTab = "students"
    let mutable isAddPersonOpen = false

    let mutable statusMessage = ""
    let mutable isErrorStatus = false

    // Selected items
    let mutable selectedCourse = Unchecked.defaultof<Course>
    let mutable selectedRoom = Unchecked.defaultof<Room>
    let mutable selectedShift = Unchecked.defaultof<Shift>
    let mutable selectedTeacher = Unchecked.defaultof<Teacher>
    let mutable selectedStudent = Unchecked.defaultof<Student>
    let mutable selectedClass = Unchecked.defaultof<ClassInfo>
    let mutable selectedEnrollment = Unchecked.defaultof<Enrollment>
    let mutable selectedReceipt = Unchecked.defaultof<PaymentReceipt>
    let mutable selectedTransferRequest = Unchecked.defaultof<TransferRequest>
    let mutable unlockReason = ""

    // Form: Course
    let mutable courseCode = ""
    let mutable courseName = ""
    let mutable courseLevel = "Cơ bản"
    let mutable courseFee = 3500000m
    let mutable courseSessions = 24
    let mutable courseDesc = ""

    // Form: Room & Shift
    let mutable roomName = ""
    let mutable roomCapacity = 15
    let mutable roomLocation = ""
    let mutable shiftName = ""
    let mutable shiftDays = "T2-T4-T6"
    let mutable shiftTime = "19:30 - 21:00"

    // Form: Teacher
    let mutable teacherCode = ""
    let mutable teacherName = ""
    let mutable teacherPhone = ""
    let mutable teacherEmail = ""
    let mutable teacherQual = "Cử nhân Sư phạm Anh"
    let mutable teacherCert = "IELTS 8.0"
    let mutable teacherRate = 300000m

    // Form: Student
    let mutable studentCode = ""
    let mutable studentName = ""
    let mutable studentPhone = ""
    let mutable studentEmail = ""
    let mutable studentDob = "2004-01-01"
    let mutable studentEntryScore = 5.0

    // Form: Class
    let mutable classCode = ""
    let mutable className = ""
    let mutable classCourse: Course = Unchecked.defaultof<Course>
    let mutable classTeacher: Teacher = Unchecked.defaultof<Teacher>
    let mutable classRoom: Room = Unchecked.defaultof<Room>
    let mutable classShift: Shift = Unchecked.defaultof<Shift>
    let mutable classStartDate = DateTimeOffset(DateTime.Today.AddDays(1.0))
    let mutable classEndDate = DateTimeOffset(DateTime.Today.AddMonths(3))
    let mutable classMaxStudents = 15

    // Form: Enrollment & Payment
    let mutable enrollStudentSel: Student = Unchecked.defaultof<Student>
    let mutable enrollClassSel: ClassInfo = Unchecked.defaultof<ClassInfo>
    let mutable enrollDiscount = 0m
    let mutable payAmount = 1000000m
    let mutable payMethod = "Tiền mặt"
    let mutable payNote = ""
    let mutable cancelReason = ""
    let mutable transferNote = ""

    // Summary stats
    let mutable totalExpectedStr = "0 đ"
    let mutable totalCollectedStr = "0 đ"
    let mutable totalDebtStr = "0 đ"
    let mutable totalStudentsCount = 0
    let mutable activeClassesCount = 0
    let mutable pendingRequestsCount = 0

    let applyFilter () =
        let q = if String.IsNullOrWhiteSpace searchText then "" else searchText.Trim().ToLowerInvariant()
        classes.Clear()
        for c in allClasses do
            if q = "" || c.Code.ToLowerInvariant().Contains(q) || c.Name.ToLowerInvariant().Contains(q) || c.TeacherName.ToLowerInvariant().Contains(q) then
                classes.Add(c)
        enrollments.Clear()
        for e in allEnrollments do
            if q = "" || e.StudentName.ToLowerInvariant().Contains(q) || e.StudentCode.ToLowerInvariant().Contains(q) || e.ClassCode.ToLowerInvariant().Contains(q) then
                enrollments.Add(e)
        receipts.Clear()
        for r in allReceipts do
            if q = "" || r.ReceiptCode.ToLowerInvariant().Contains(q) || r.StudentName.ToLowerInvariant().Contains(q) || r.ClassName.ToLowerInvariant().Contains(q) then
                receipts.Add(r)
        teachers.Clear()
        for t in allTeachers do
            if q = "" || t.Code.ToLowerInvariant().Contains(q) || t.FullName.ToLowerInvariant().Contains(q) then
                teachers.Add(t)
        students.Clear()
        for s in allStudents do
            if q = "" || s.Code.ToLowerInvariant().Contains(q) || s.FullName.ToLowerInvariant().Contains(q) || s.Phone.ToLowerInvariant().Contains(q) then
                students.Add(s)

    let reloadAll () =
        courses.Clear()
        for c in BusinessService.getCourses true do courses.Add(c)
        rooms.Clear()
        for r in BusinessService.getRooms() do rooms.Add(r)
        shifts.Clear()
        for s in BusinessService.getShifts() do shifts.Add(s)

        allTeachers <- BusinessService.getTeachers true
        allStudents <- BusinessService.getStudents true
        allClasses <- BusinessService.getClasses()
        allEnrollments <- BusinessService.getEnrollments()
        allReceipts <- BusinessService.getReceipts()
        applyFilter()

        transferRequests.Clear()
        let reqs = BusinessService.getTransferRequests()
        for tr in reqs do transferRequests.Add(tr)

        let rep =
            if useDateFilter then
                BusinessService.getRevenueReportByCourseFiltered (Some reportFromDate.DateTime) (Some reportToDate.DateTime)
            else
                BusinessService.getRevenueReportByCourse()
        revenueRows.Clear()
        for row in rep do revenueRows.Add(row)

        payrollRows.Clear()
        for pr in BusinessService.getTeacherPayroll() do payrollRows.Add(pr)

        let totExp = rep |> List.sumBy (fun x -> x.TotalExpected)
        let totCol = rep |> List.sumBy (fun x -> x.TotalCollected)
        let totDebt = rep |> List.sumBy (fun x -> x.TotalDebt)
        let totPass = rep |> List.sumBy (fun x -> x.PassCount)
        let totFail = rep |> List.sumBy (fun x -> x.FailCount)
        this.TotalExpectedStr <- sprintf "%s đ" (totExp.ToString("N0"))
        this.TotalCollectedStr <- sprintf "%s đ" (totCol.ToString("N0"))
        this.TotalDebtStr <- sprintf "%s đ" (totDebt.ToString("N0"))
        this.TotalStudentsCount <- allStudents |> List.filter (fun s -> s.IsActive) |> List.length
        this.ActiveClassesCount <- allClasses |> List.filter (fun c -> c.Status <> ClassStatus.Completed) |> List.length
        this.PendingRequestsCount <- reqs |> List.filter (fun r -> r.Status = "Chờ duyệt") |> List.length

        let names = rep |> List.map (fun r -> r.CourseName) |> Array.ofList
        let collectedVals = rep |> List.map (fun r -> float r.TotalCollected / 1_000_000.0) |> Array.ofList
        let debtVals = rep |> List.map (fun r -> float r.TotalDebt / 1_000_000.0) |> Array.ofList

        let s1 = ColumnSeries<float>(Name = "Đã thu (Triệu đ)", Values = collectedVals) :> ISeries
        let s2 = ColumnSeries<float>(Name = "Công nợ (Triệu đ)", Values = debtVals) :> ISeries
        this.RevenueSeries <- [| s1; s2 |]
        this.XAxes <- [| Axis(Labels = names) |]

        let pPass = PieSeries<int>(Name = "Đạt", Values = [| totPass |]) :> ISeries
        let pFail = PieSeries<int>(Name = "Chưa đạt", Values = [| totFail |]) :> ISeries
        this.PassFailSeries <- [| pPass; pFail |]

        if obj.ReferenceEquals(classCourse, null) && courses.Count > 0 then this.ClassCourse <- courses.[0]
        if obj.ReferenceEquals(classTeacher, null) && allTeachers.Length > 0 then this.ClassTeacher <- allTeachers.[0]
        if obj.ReferenceEquals(classRoom, null) && rooms.Count > 0 then this.ClassRoom <- rooms.[0]
        if obj.ReferenceEquals(classShift, null) && shifts.Count > 0 then this.ClassShift <- shifts.[0]
        if obj.ReferenceEquals(enrollStudentSel, null) && allStudents.Length > 0 then this.EnrollStudentSel <- allStudents.[0]
        if obj.ReferenceEquals(enrollClassSel, null) && allClasses.Length > 0 then this.EnrollClassSel <- allClasses.[0]

    do reloadAll()

    override _.SetSection(sectionKey: string) =
        this.ActiveSection <- sectionKey

    member _.ActiveSection
        with get () = activeSection
        and set v =
            this.SetProperty(&activeSection, v) |> ignore
            this.OnPropertyChanged("IsDashboardSection")
            this.OnPropertyChanged("IsClassesSection")
            this.OnPropertyChanged("IsEnrollFeeSection")
            this.OnPropertyChanged("IsPeopleSection")
            this.OnPropertyChanged("IsCatalogSection")
            this.OnPropertyChanged("IsRequestsSection")

    member _.IsDashboardSection = activeSection = "dashboard"
    member _.IsClassesSection = activeSection = "classes"
    member _.IsEnrollFeeSection = activeSection = "enroll_fee"
    member _.IsPeopleSection = activeSection = "people"
    member _.IsCatalogSection = activeSection = "catalog"
    member _.IsRequestsSection = activeSection = "requests"

    member _.SearchText
        with get () = searchText
        and set v =
            this.SetProperty(&searchText, v) |> ignore
            applyFilter()

    member _.IsCreateClassOpen with get () = isCreateClassOpen and set v = this.SetProperty(&isCreateClassOpen, v) |> ignore
    member _.ToggleCreateClassCommand = ActionCommand(fun _ -> this.IsCreateClassOpen <- not isCreateClassOpen)

    member _.IsEnrollPanelOpen with get () = isEnrollPanelOpen and set v = this.SetProperty(&isEnrollPanelOpen, v) |> ignore
    member _.ToggleEnrollPanelCommand = ActionCommand(fun _ -> this.IsEnrollPanelOpen <- not isEnrollPanelOpen)

    member _.PeopleSubTab
        with get () = peopleSubTab
        and set v =
            this.SetProperty(&peopleSubTab, v) |> ignore
            this.OnPropertyChanged("IsStudentsSubTab")
            this.OnPropertyChanged("IsTeachersSubTab")

    member _.IsStudentsSubTab = peopleSubTab = "students"
    member _.IsTeachersSubTab = peopleSubTab = "teachers"
    member _.SwitchPeopleTabCommand = ActionCommand(fun p -> this.PeopleSubTab <- string p)

    member _.IsAddPersonOpen with get () = isAddPersonOpen and set v = this.SetProperty(&isAddPersonOpen, v) |> ignore
    member _.ToggleAddPersonCommand = ActionCommand(fun _ -> this.IsAddPersonOpen <- not isAddPersonOpen)

    member _.Courses = courses
    member _.Rooms = rooms
    member _.Shifts = shifts
    member _.Teachers = teachers
    member _.Students = students
    member _.Classes = classes
    member _.Enrollments = enrollments
    member _.Receipts = receipts
    member _.TransferRequests = transferRequests
    member _.RevenueRows = revenueRows
    member _.PayrollRows = payrollRows
    member _.SelectedClassSessions = selectedClassSessions
    member _.PaymentMethods = [| "Tiền mặt"; "Chuyển khoản"; "Thẻ POS" |]

    member _.RevenueSeries with get () = revenueSeries and set v = this.SetProperty(&revenueSeries, v) |> ignore
    member _.XAxes with get () = xAxes and set v = this.SetProperty(&xAxes, v) |> ignore
    member _.PassFailSeries with get () = passFailSeries and set v = this.SetProperty(&passFailSeries, v) |> ignore
    member _.ReportFromDate with get () = reportFromDate and set v = this.SetProperty(&reportFromDate, v) |> ignore
    member _.ReportToDate with get () = reportToDate and set v = this.SetProperty(&reportToDate, v) |> ignore

    member _.ApplyReportFilterCommand =
        ActionCommand(fun _ ->
            useDateFilter <- true
            reloadAll()
            this.SetStatus(&statusMessage, &isErrorStatus, sprintf "Đã lọc báo cáo từ %s đến %s." (reportFromDate.ToString("dd/MM/yyyy")) (reportToDate.ToString("dd/MM/yyyy")), false)
        )

    member _.ClearReportFilterCommand =
        ActionCommand(fun _ ->
            useDateFilter <- false
            reloadAll()
            this.SetStatus(&statusMessage, &isErrorStatus, "Đang hiển thị toàn bộ thời gian.", false)
        )

    member _.StatusMessage = statusMessage
    member _.IsErrorStatus = isErrorStatus
    member _.IsSuccessStatus = not isErrorStatus && not (String.IsNullOrEmpty statusMessage)
    member _.HasStatus = not (String.IsNullOrEmpty statusMessage)

    member _.TotalExpectedStr with get () = totalExpectedStr and set v = this.SetProperty(&totalExpectedStr, v) |> ignore
    member _.TotalCollectedStr with get () = totalCollectedStr and set v = this.SetProperty(&totalCollectedStr, v) |> ignore
    member _.TotalDebtStr with get () = totalDebtStr and set v = this.SetProperty(&totalDebtStr, v) |> ignore
    member _.TotalStudentsCount with get () = totalStudentsCount and set v = this.SetProperty(&totalStudentsCount, v) |> ignore
    member _.ActiveClassesCount with get () = activeClassesCount and set v = this.SetProperty(&activeClassesCount, v) |> ignore
    member _.PendingRequestsCount with get () = pendingRequestsCount and set v = this.SetProperty(&pendingRequestsCount, v) |> ignore

    member _.SelectedCourse
        with get () = selectedCourse
        and set v =
            this.SetProperty(&selectedCourse, v) |> ignore
            if not (obj.ReferenceEquals(v, null)) then
                this.CourseCode <- v.Code
                this.CourseName <- v.Name
                this.CourseLevel <- v.Level
                this.CourseFee <- v.TuitionFee
                this.CourseSessions <- v.TotalSessions
                this.CourseDesc <- v.Description

    member _.SelectedRoom
        with get () = selectedRoom
        and set v =
            this.SetProperty(&selectedRoom, v) |> ignore
            if not (obj.ReferenceEquals(v, null)) then
                this.RoomName <- v.Name
                this.RoomCapacity <- v.Capacity
                this.RoomLocation <- v.Location

    member _.SelectedShift
        with get () = selectedShift
        and set v =
            this.SetProperty(&selectedShift, v) |> ignore
            if not (obj.ReferenceEquals(v, null)) then
                this.ShiftName <- v.Name
                this.ShiftDays <- v.DaysOfWeek
                this.ShiftTime <- v.TimeRange

    member _.SelectedTeacher
        with get () = selectedTeacher
        and set v =
            this.SetProperty(&selectedTeacher, v) |> ignore
            this.OnPropertyChanged("HasSelectedTeacher")
            if not (obj.ReferenceEquals(v, null)) then
                this.TeacherCode <- v.Code
                this.TeacherName <- v.FullName
                this.TeacherPhone <- v.Phone
                this.TeacherEmail <- v.Email
                this.TeacherQual <- v.Qualification
                this.TeacherCert <- v.Certificate
                this.TeacherRate <- v.HourlyRate
    member _.HasSelectedTeacher = not (obj.ReferenceEquals(selectedTeacher, null))

    member _.SelectedStudent
        with get () = selectedStudent
        and set v =
            this.SetProperty(&selectedStudent, v) |> ignore
            this.OnPropertyChanged("HasSelectedStudent")
            if not (obj.ReferenceEquals(v, null)) then
                this.StudentCode <- v.Code
                this.StudentName <- v.FullName
                this.StudentPhone <- v.Phone
                this.StudentEmail <- v.Email
                this.StudentDob <- v.DateOfBirth
                this.StudentEntryScore <- v.EntryScore
    member _.HasSelectedStudent = not (obj.ReferenceEquals(selectedStudent, null))

    member _.SelectedClass
        with get () = selectedClass
        and set v =
            this.SetProperty(&selectedClass, v) |> ignore
            this.OnPropertyChanged("HasSelectedClass")
            selectedClassSessions.Clear()
            if not (obj.ReferenceEquals(v, null)) then
                for cs in BusinessService.getClassSessions v.Id do selectedClassSessions.Add(cs)
                this.ClassCode <- v.Code
                this.ClassName <- v.Name
                this.ClassMaxStudents <- v.MaxStudents
                match DateTime.TryParse(v.StartDate) with true, d -> this.ClassStartDate <- DateTimeOffset(d) | _ -> ()
                match DateTime.TryParse(v.EndDate) with true, d -> this.ClassEndDate <- DateTimeOffset(d) | _ -> ()
                courses |> Seq.tryFind (fun c -> c.Id = v.CourseId) |> Option.iter (fun c -> this.ClassCourse <- c)
                allTeachers |> List.tryFind (fun t -> t.Id = v.TeacherId) |> Option.iter (fun t -> this.ClassTeacher <- t)
                rooms |> Seq.tryFind (fun r -> r.Id = v.RoomId) |> Option.iter (fun r -> this.ClassRoom <- r)
                shifts |> Seq.tryFind (fun s -> s.Id = v.ShiftId) |> Option.iter (fun s -> this.ClassShift <- s)
    member _.HasSelectedClass = not (obj.ReferenceEquals(selectedClass, null))
    member _.UnlockReason with get () = unlockReason and set v = this.SetProperty(&unlockReason, v) |> ignore

    member _.SelectedEnrollment
        with get () = selectedEnrollment
        and set v =
            this.SetProperty(&selectedEnrollment, v) |> ignore
            this.OnPropertyChanged("HasSelectedEnrollment")
            if not (obj.ReferenceEquals(v, null)) && v.RemainingDebt > 0m then
                this.PayAmount <- v.RemainingDebt
    member _.HasSelectedEnrollment = not (obj.ReferenceEquals(selectedEnrollment, null))

    member _.SelectedReceipt with get () = selectedReceipt and set v = this.SetProperty(&selectedReceipt, v) |> ignore
    member _.SelectedTransferRequest
        with get () = selectedTransferRequest
        and set v =
            this.SetProperty(&selectedTransferRequest, v) |> ignore
            this.OnPropertyChanged("HasSelectedTransferRequest")
    member _.HasSelectedTransferRequest = not (obj.ReferenceEquals(selectedTransferRequest, null))

    member _.CourseCode with get () = courseCode and set v = this.SetProperty(&courseCode, v) |> ignore
    member _.CourseName with get () = courseName and set v = this.SetProperty(&courseName, v) |> ignore
    member _.CourseLevel with get () = courseLevel and set v = this.SetProperty(&courseLevel, v) |> ignore
    member _.CourseFee with get () = courseFee and set v = this.SetProperty(&courseFee, v) |> ignore
    member _.CourseSessions with get () = courseSessions and set v = this.SetProperty(&courseSessions, v) |> ignore
    member _.CourseDesc with get () = courseDesc and set v = this.SetProperty(&courseDesc, v) |> ignore

    member _.RoomName with get () = roomName and set v = this.SetProperty(&roomName, v) |> ignore
    member _.RoomCapacity with get () = roomCapacity and set v = this.SetProperty(&roomCapacity, v) |> ignore
    member _.RoomLocation with get () = roomLocation and set v = this.SetProperty(&roomLocation, v) |> ignore
    member _.ShiftName with get () = shiftName and set v = this.SetProperty(&shiftName, v) |> ignore
    member _.ShiftDays with get () = shiftDays and set v = this.SetProperty(&shiftDays, v) |> ignore
    member _.ShiftTime with get () = shiftTime and set v = this.SetProperty(&shiftTime, v) |> ignore

    member _.TeacherCode with get () = teacherCode and set v = this.SetProperty(&teacherCode, v) |> ignore
    member _.TeacherName with get () = teacherName and set v = this.SetProperty(&teacherName, v) |> ignore
    member _.TeacherPhone with get () = teacherPhone and set v = this.SetProperty(&teacherPhone, v) |> ignore
    member _.TeacherEmail with get () = teacherEmail and set v = this.SetProperty(&teacherEmail, v) |> ignore
    member _.TeacherQual with get () = teacherQual and set v = this.SetProperty(&teacherQual, v) |> ignore
    member _.TeacherCert with get () = teacherCert and set v = this.SetProperty(&teacherCert, v) |> ignore
    member _.TeacherRate with get () = teacherRate and set v = this.SetProperty(&teacherRate, v) |> ignore

    member _.StudentCode with get () = studentCode and set v = this.SetProperty(&studentCode, v) |> ignore
    member _.StudentName with get () = studentName and set v = this.SetProperty(&studentName, v) |> ignore
    member _.StudentPhone with get () = studentPhone and set v = this.SetProperty(&studentPhone, v) |> ignore
    member _.StudentEmail with get () = studentEmail and set v = this.SetProperty(&studentEmail, v) |> ignore
    member _.StudentDob with get () = studentDob and set v = this.SetProperty(&studentDob, v) |> ignore
    member _.StudentEntryScore with get () = studentEntryScore and set v = this.SetProperty(&studentEntryScore, v) |> ignore

    member _.ClassCode with get () = classCode and set v = this.SetProperty(&classCode, v) |> ignore
    member _.ClassName with get () = className and set v = this.SetProperty(&className, v) |> ignore
    member _.ClassCourse with get () = classCourse and set v = this.SetProperty(&classCourse, v) |> ignore
    member _.ClassTeacher with get () = classTeacher and set v = this.SetProperty(&classTeacher, v) |> ignore
    member _.ClassRoom with get () = classRoom and set v = this.SetProperty(&classRoom, v) |> ignore
    member _.ClassShift with get () = classShift and set v = this.SetProperty(&classShift, v) |> ignore
    member _.ClassStartDate with get () = classStartDate and set v = this.SetProperty(&classStartDate, v) |> ignore
    member _.ClassEndDate with get () = classEndDate and set v = this.SetProperty(&classEndDate, v) |> ignore
    member _.ClassMaxStudents with get () = classMaxStudents and set v = this.SetProperty(&classMaxStudents, v) |> ignore

    member _.EnrollStudentSel with get () = enrollStudentSel and set v = this.SetProperty(&enrollStudentSel, v) |> ignore
    member _.EnrollClassSel with get () = enrollClassSel and set v = this.SetProperty(&enrollClassSel, v) |> ignore
    member _.EnrollDiscount with get () = enrollDiscount and set v = this.SetProperty(&enrollDiscount, v) |> ignore

    member _.PayAmount with get () = payAmount and set v = this.SetProperty(&payAmount, v) |> ignore
    member _.PayMethod with get () = payMethod and set v = this.SetProperty(&payMethod, v) |> ignore
    member _.PayNote with get () = payNote and set v = this.SetProperty(&payNote, v) |> ignore
    member _.CancelReason with get () = cancelReason and set v = this.SetProperty(&cancelReason, v) |> ignore
    member _.TransferNote with get () = transferNote and set v = this.SetProperty(&transferNote, v) |> ignore

    // Commands
    member _.AddCourseCommand =
        ActionCommand(fun _ ->
            match BusinessService.saveCourse None courseCode courseName courseLevel courseFee courseSessions courseDesc currentUser.Username with
            | Ok msg ->
                this.CourseCode <- ""; this.CourseName <- ""; this.CourseDesc <- ""
                reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
            | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.UpdateCourseCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedCourse, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn khóa học cần sửa.", true)
            else
                match BusinessService.saveCourse (Some selectedCourse.Id) courseCode courseName courseLevel courseFee courseSessions courseDesc currentUser.Username with
                | Ok msg -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.SoftDeleteCourseCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedCourse, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn khóa học.", true)
            else
                match BusinessService.softDeleteCourse selectedCourse.Id currentUser.Username with
                | Ok msg -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.AddRoomCommand =
        ActionCommand(fun _ ->
            match BusinessService.addRoom roomName roomCapacity roomLocation currentUser.Username with
            | Ok msg -> this.RoomName <- ""; this.RoomLocation <- ""; reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
            | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.UpdateRoomCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedRoom, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn phòng học cần sửa.", true)
            else
                match BusinessService.updateRoom selectedRoom.Id roomName roomCapacity roomLocation currentUser.Username with
                | Ok msg -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.AddShiftCommand =
        ActionCommand(fun _ ->
            match BusinessService.addShift shiftName shiftDays shiftTime currentUser.Username with
            | Ok msg -> this.ShiftName <- ""; reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
            | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.UpdateShiftCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedShift, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn ca học cần sửa.", true)
            else
                match BusinessService.updateShift selectedShift.Id shiftName shiftDays shiftTime currentUser.Username with
                | Ok msg -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.AddTeacherCommand =
        ActionCommand(fun _ ->
            match BusinessService.createTeacher teacherCode teacherName teacherPhone teacherEmail teacherQual teacherCert teacherRate currentUser.Username with
            | Ok msg -> this.TeacherCode <- ""; this.TeacherName <- ""; this.TeacherPhone <- ""; this.TeacherEmail <- ""; reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
            | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.UpdateTeacherCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedTeacher, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn giảng viên cần sửa.", true)
            else
                match BusinessService.updateTeacher selectedTeacher.Id teacherName teacherPhone teacherEmail teacherQual teacherCert teacherRate currentUser.Username with
                | Ok msg -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.SoftDeleteTeacherCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedTeacher, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn giảng viên.", true)
            else
                match BusinessService.softDeleteTeacher selectedTeacher.Id currentUser.Username with
                | Ok msg -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.AddStudentCommand =
        ActionCommand(fun _ ->
            match BusinessService.createStudent studentCode studentName studentPhone studentEmail studentDob studentEntryScore currentUser.Username with
            | Ok msg -> this.StudentCode <- ""; this.StudentName <- ""; this.StudentPhone <- ""; this.StudentEmail <- ""; reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
            | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.UpdateStudentCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedStudent, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn học viên cần sửa.", true)
            else
                match BusinessService.updateStudent selectedStudent.Id studentName studentPhone studentEmail studentDob studentEntryScore currentUser.Username with
                | Ok msg -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.SoftDeleteStudentCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedStudent, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn học viên.", true)
            else
                match BusinessService.softDeleteStudent selectedStudent.Id currentUser.Username with
                | Ok msg -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.CreateClassCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(classCourse, null) || obj.ReferenceEquals(classTeacher, null) || obj.ReferenceEquals(classRoom, null) || obj.ReferenceEquals(classShift, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn đầy đủ Khóa học, Giảng viên, Phòng học và Ca học.", true)
            else
                match BusinessService.createClass classCode className classCourse.Id classTeacher.Id classRoom.Id classShift.Id classStartDate.DateTime classEndDate.DateTime classMaxStudents currentUser.Username with
                | Ok msg ->
                    this.ClassCode <- ""; this.ClassName <- ""
                    this.IsCreateClassOpen <- false
                    reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.UpdateClassCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedClass, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn lớp học cần sửa.", true)
            elif obj.ReferenceEquals(classCourse, null) || obj.ReferenceEquals(classTeacher, null) || obj.ReferenceEquals(classRoom, null) || obj.ReferenceEquals(classShift, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn đầy đủ Khóa học, Giảng viên, Phòng học và Ca học.", true)
            else
                match BusinessService.updateClass selectedClass.Id className classCourse.Id classTeacher.Id classRoom.Id classShift.Id classStartDate.DateTime classEndDate.DateTime classMaxStudents currentUser.Username with
                | Ok msg ->
                    this.IsCreateClassOpen <- false
                    reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.UnlockClassCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedClass, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn lớp đã kết thúc cần mở khóa.", true)
            else
                match BusinessService.unlockCompletedClass selectedClass.Id unlockReason currentUser.Username with
                | Ok msg -> this.UnlockReason <- ""; reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.SetClassStatusCommand =
        ActionCommand(fun param ->
            if obj.ReferenceEquals(selectedClass, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn một lớp học trong danh sách.", true)
            else
                let st = string param
                match BusinessService.updateClassStatus selectedClass.Id st currentUser.Username with
                | Ok msg -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.EnrollStudentCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(enrollStudentSel, null) || obj.ReferenceEquals(enrollClassSel, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn Học viên và Lớp học.", true)
            else
                match BusinessService.enrollStudent enrollStudentSel.Id enrollClassSel.Id enrollDiscount currentUser.Username with
                | Ok msg ->
                    this.EnrollDiscount <- 0m
                    reloadAll()
                    if enrollments.Count > 0 then this.SelectedEnrollment <- enrollments.[0]
                    this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.CreateReceiptCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedEnrollment, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn một hồ sơ Ghi danh/Công nợ ở bảng bên trái.", true)
            else
                match BusinessService.createPaymentReceipt selectedEnrollment.Id payAmount payMethod payNote currentUser.Username with
                | Ok msg -> this.PayNote <- ""; reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.CancelReceiptCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedReceipt, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn phiếu thu cần hủy.", true)
            else
                match BusinessService.cancelPaymentReceipt selectedReceipt.Id cancelReason currentUser.Username currentUser.Role with
                | Ok msg -> this.CancelReason <- ""; reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.ExportReceiptPdfCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedReceipt, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn phiếu thu để xuất PDF.", true)
            else
                async {
                    let defaultName = sprintf "%s.pdf" selectedReceipt.ReceiptCode
                    let! pathOpt = FilePickerService.pickSaveFileAsync "Lưu Biên lai PDF" defaultName "PDF Files" [ "*.pdf" ]
                    match pathOpt with
                    | None -> ()
                    | Some filePath ->
                        let cfg = BusinessService.getSystemConfig()
                        match ExportService.exportReceiptToPdf selectedReceipt cfg filePath with
                        | Ok msg ->
                            FilePickerService.openWithDefaultApp filePath
                            this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                        | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
                } |> Async.StartImmediate
        )

    member _.ExportExcelReportCommand =
        ActionCommand(fun _ ->
            async {
                let defaultName = sprintf "BaoCaoDoanhThu_%s.xlsx" (DateTime.Now.ToString("yyyyMMdd_HHmmss"))
                let! pathOpt = FilePickerService.pickSaveFileAsync "Lưu Báo cáo Excel" defaultName "Excel Workbook" [ "*.xlsx" ]
                match pathOpt with
                | None -> ()
                | Some filePath ->
                    let rows = revenueRows |> Seq.toList
                    match ExportService.exportReportToExcel rows filePath with
                    | Ok msg ->
                        FilePickerService.openWithDefaultApp filePath
                        this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                    | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
            } |> Async.StartImmediate
        )

    member _.ApproveTransferCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedTransferRequest, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn yêu cầu cần duyệt.", true)
            else
                match BusinessService.processTransferRequest selectedTransferRequest.Id true transferNote currentUser.Username with
                | Ok msg -> this.TransferNote <- ""; reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.RejectTransferCommand =
        ActionCommand(fun _ ->
            if obj.ReferenceEquals(selectedTransferRequest, null) then
                this.SetStatus(&statusMessage, &isErrorStatus, "Vui lòng chọn yêu cầu cần từ chối.", true)
            else
                match BusinessService.processTransferRequest selectedTransferRequest.Id false transferNote currentUser.Username with
                | Ok msg -> this.TransferNote <- ""; reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, msg, false)
                | Error err -> this.SetStatus(&statusMessage, &isErrorStatus, err, true)
        )

    member _.RefreshCommand =
        ActionCommand(fun _ -> reloadAll(); this.SetStatus(&statusMessage, &isErrorStatus, "Đã làm mới toàn bộ dữ liệu.", false))
