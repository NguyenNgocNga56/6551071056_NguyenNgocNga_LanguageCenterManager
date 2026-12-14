namespace LanguageCenterManager.Models

open System

module Roles =
    let [<Literal>] Admin = "Admin"
    let [<Literal>] Manager = "QuanLy"
    let [<Literal>] Teacher = "GiangVien"
    let [<Literal>] Student = "HocVien"

    let displayName role =
        match role with
        | Admin -> "Quản trị viên (Admin)"
        | Manager -> "Quản lý / Giáo vụ"
        | Teacher -> "Giảng viên"
        | Student -> "Học viên"
        | _ -> role

module ClassStatus =
    let [<Literal>] Enrolling = "Đang tuyển sinh"
    let [<Literal>] InProgress = "Đang học"
    let [<Literal>] Completed = "Đã kết thúc"

module EnrollmentStatus =
    let [<Literal>] Active = "Đang học"
    let [<Literal>] Transferred = "Đã chuyển lớp"
    let [<Literal>] Reserved = "Bảo lưu"

module AttendanceStatus =
    let [<Literal>] Present = "Có mặt"
    let [<Literal>] ExcusedAbsent = "Vắng có phép"
    let [<Literal>] UnexcusedAbsent = "Vắng không phép"
    let [<Literal>] Late = "Đi trễ"

    let all = [ Present; ExcusedAbsent; UnexcusedAbsent; Late ]

module PaymentStatus =
    let [<Literal>] Unpaid = "Chưa đóng"
    let [<Literal>] Partial = "Đóng một phần"
    let [<Literal>] Paid = "Đã đóng đủ"

[<CLIMutable>]
type UserAccount = {
    Id: int
    Username: string
    PasswordHash: string
    FullName: string
    Email: string
    Phone: string
    Role: string
    IsActive: bool
    LinkedTeacherId: int option
    LinkedStudentId: int option
    CreatedAt: string
} with
    member this.RoleDisplay = Roles.displayName this.Role
    member this.StatusDisplay = if this.IsActive then "Hoạt động" else "Đã khóa"

[<CLIMutable>]
type SystemConfig = {
    Id: int
    CenterName: string
    Address: string
    Phone: string
    DefaultMaxStudents: int
    PassingScore: float
    MaxAbsentPercent: float
    LogoPath: string
}

[<CLIMutable>]
type Course = {
    Id: int
    Code: string
    Name: string
    Level: string
    TuitionFee: decimal
    TotalSessions: int
    Description: string
    IsActive: bool
} with
    member this.StatusDisplay = if this.IsActive then "Đang mở" else "Ngừng hoạt động"
    member this.DisplayLabel = sprintf "%s - %s (%s)" this.Code this.Name this.Level

[<CLIMutable>]
type Room = {
    Id: int
    Name: string
    Capacity: int
    Location: string
    IsActive: bool
} with
    member this.DisplayLabel = sprintf "%s (Sức chứa: %d)" this.Name this.Capacity
    member this.StatusDisplay = if this.IsActive then "Sẵn sàng" else "Ngừng sử dụng"

[<CLIMutable>]
type Shift = {
    Id: int
    Name: string
    DaysOfWeek: string // e.g., "T2-T4-T6"
    TimeRange: string  // e.g., "18:00 - 19:30"
    IsActive: bool
} with
    member this.DisplayLabel = sprintf "%s (%s | %s)" this.Name this.DaysOfWeek this.TimeRange

[<CLIMutable>]
type Teacher = {
    Id: int
    Code: string
    FullName: string
    Phone: string
    Email: string
    Qualification: string
    Certificate: string
    HourlyRate: decimal
    IsActive: bool
} with
    member this.StatusDisplay = if this.IsActive then "Đang công tác" else "Đã nghỉ"
    member this.DisplayLabel = sprintf "%s - %s" this.Code this.FullName

[<CLIMutable>]
type Student = {
    Id: int
    Code: string
    FullName: string
    Phone: string
    Email: string
    DateOfBirth: string
    EntryScore: float
    IsActive: bool
} with
    member this.StatusDisplay = if this.IsActive then "Đang theo học" else "Ngừng học"
    member this.DisplayLabel = sprintf "%s - %s" this.Code this.FullName

[<CLIMutable>]
type ClassInfo = {
    Id: int
    Code: string
    Name: string
    CourseId: int
    CourseName: string
    TuitionFee: decimal
    TotalSessions: int
    TeacherId: int
    TeacherName: string
    RoomId: int
    RoomName: string
    RoomCapacity: int
    ShiftId: int
    ShiftName: string
    DaysOfWeek: string
    TimeRange: string
    StartDate: string
    EndDate: string
    MaxStudents: int
    CurrentStudents: int
    Status: string
    IsUnlockedForEdit: bool
    UnlockReason: string
} with
    member this.ScheduleDisplay = sprintf "%s (%s)" this.DaysOfWeek this.TimeRange
    member this.CapacityDisplay = sprintf "%d / %d" this.CurrentStudents this.MaxStudents
    member this.DisplayLabel = sprintf "%s - %s (%d/%d HV)" this.Code this.Name this.CurrentStudents this.MaxStudents
    member this.EffectiveStatusDisplay =
        if this.Status = ClassStatus.Completed && this.IsUnlockedForEdit then "Đã kết thúc (Mở khóa)"
        else this.Status

[<CLIMutable>]
type Enrollment = {
    Id: int
    StudentId: int
    StudentCode: string
    StudentName: string
    ClassId: int
    ClassCode: string
    ClassName: string
    CourseId: int
    CourseName: string
    ScheduleDisplay: string
    RoomName: string
    TeacherName: string
    EnrolledAt: string
    Status: string
    OriginalFee: decimal
    DiscountAmount: decimal
    FinalFee: decimal
    PaidAmount: decimal
    RemainingDebt: decimal
    PaymentStatus: string
    MidtermScore: float option
    FinalExamScore: float option
    ListeningScore: float option
    SpeakingScore: float option
    ReadingScore: float option
    WritingScore: float option
    FinalScore: float option
    IsPassed: bool option
    TeacherComment: string
    AbsentCount: int
    TotalSessions: int
} with
    member this.ResultDisplay =
        match this.IsPassed with
        | Some true -> "Đạt"
        | Some false -> "Chưa đạt"
        | None -> "Chưa xét"
    member this.FinalScoreDisplay =
        match this.FinalScore with
        | Some s -> sprintf "%.2f" s
        | None -> "-"
    member this.AbsentRateDisplay =
        if this.TotalSessions <= 0 then "0%"
        else sprintf "%d/%d (%.0f%%)" this.AbsentCount this.TotalSessions (float this.AbsentCount * 100.0 / float this.TotalSessions)

[<CLIMutable>]
type PaymentReceipt = {
    Id: int
    ReceiptCode: string
    EnrollmentId: int
    StudentId: int
    StudentCode: string
    StudentName: string
    ClassName: string
    Amount: decimal
    PaymentMethod: string
    PaymentDate: string
    CreatedBy: string
    Note: string
    IsCancelled: bool
    CancelReason: string
} with
    member this.StatusDisplay = if this.IsCancelled then "Đã hủy" else "Hợp lệ"

[<CLIMutable>]
type AttendanceRecord = {
    Id: int
    EnrollmentId: int
    StudentId: int
    StudentCode: string
    StudentName: string
    ClassId: int
    SessionDate: string
    SessionNumber: int
    Status: string
    Note: string
}

[<CLIMutable>]
type TransferRequest = {
    Id: int
    StudentId: int
    StudentName: string
    FromEnrollmentId: int
    FromClassId: int
    FromClassName: string
    RequestType: string // "Chuyển lớp" | "Bảo lưu"
    TargetClassId: int option
    TargetClassName: string
    Reason: string
    Status: string // "Chờ duyệt" | "Đã duyệt" | "Từ chối"
    CreatedAt: string
    ProcessedBy: string
    ProcessedNote: string
}

[<CLIMutable>]
type AuditLogEntry = {
    Id: int
    Username: string
    UserRole: string
    Action: string
    EntityType: string
    EntityId: string
    Details: string
    CreatedAt: string
}

[<CLIMutable>]
type RevenueByCourseRow = {
    CourseName: string
    ClassCount: int
    EnrollmentCount: int
    TotalExpected: decimal
    TotalCollected: decimal
    TotalDebt: decimal
    PassCount: int
    FailCount: int
}

[<CLIMutable>]
type ClassSession = {
    Id: int
    ClassId: int
    ClassCode: string
    ClassName: string
    TimeRange: string
    RoomName: string
    TeacherName: string
    SessionNumber: int
    SessionDate: string
    DayOfWeekLabel: string
    Status: string
}

[<CLIMutable>]
type TeacherPayrollRow = {
    TeacherId: int
    TeacherCode: string
    TeacherName: string
    HourlyRate: decimal
    SessionsTaught: int
    HoursTaught: float
    TotalSalary: decimal
}

[<CLIMutable>]
type PasswordResetRequest = {
    Id: int
    Username: string
    ContactInfo: string
    Reason: string
    Status: string
    CreatedAt: string
    ProcessedBy: string
}
