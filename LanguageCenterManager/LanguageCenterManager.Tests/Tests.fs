module LanguageCenterManager.Tests

open System
open System.IO
open Microsoft.Data.Sqlite
open Xunit
open LanguageCenterManager.Data
open LanguageCenterManager.Models
open LanguageCenterManager.Services

let private resetDb () =
    SqliteConnection.ClearAllPools()
    if File.Exists Database.dbPath then
        File.Delete Database.dbPath
    Database.initialize()

let private assertOk (res: Result<'a, string>) =
    match res with
    | Ok v -> v
    | Error err -> failwithf "Expected Ok, got Error: %s" err

let private assertErrorContains (needle: string) (res: Result<'a, string>) =
    match res with
    | Error err -> Assert.Contains(needle, err)
    | Ok v -> failwithf "Expected Error containing '%s', got Ok: %A" needle v

[<Fact>]
let ``Auth RB01 RB02 and PBKDF2 Password Hashing work strictly`` () =
    resetDb()

    // PBKDF2 check
    let h = Database.hashPassword "Demo@2026"
    Assert.StartsWith("PBKDF2$", h)
    Assert.True(Database.verifyPassword "Demo@2026" h)
    Assert.False(Database.verifyPassword "Wrong" h)

    // RB02: Locked account cannot login
    BusinessService.login "hv_locked" "123456" |> assertErrorContains "RB02"

    // Valid login & RB01 duplicate username
    let admin = BusinessService.login "admin" "123456" |> assertOk
    BusinessService.createUser "admin" "123456" "Dup" "" "" Roles.Admin admin.Username
    |> assertErrorContains "RB01"

[<Fact>]
let ``Forgot Password Request and Admin Approval workflow`` () =
    resetDb()
    let admin = BusinessService.login "admin" "123456" |> assertOk
    let hv = BusinessService.login "hv_an" "123456" |> assertOk
    let _ = BusinessService.changePassword hv.Id "123456" "NewSecret" |> assertOk

    let _ = BusinessService.submitPasswordResetRequest "hv_an" "an.nv@gmail.com" "Quên mật khẩu" |> assertOk
    let req = BusinessService.getPasswordResetRequests() |> List.find (fun r -> r.Username = "hv_an" && r.Status = "Chờ duyệt")
    let _ = BusinessService.processPasswordResetRequest req.Id true admin.Username |> assertOk

    let loggedIn = BusinessService.login "hv_an" "123456" |> assertOk
    Assert.Equal("hv_an", loggedIn.Username)

[<Fact>]
let ``Class Scheduling RB04 RB05 RB06 RB07 and Auto Session Generation`` () =
    resetDb()
    let quanly = BusinessService.login "quanly" "123456" |> assertOk

    // RB04: EndDate <= StartDate
    BusinessService.createClass "C-RB04" "Test" 1 1 1 1 (DateTime(2026,12,10)) (DateTime(2026,12,5)) 10 quanly.Username
    |> assertErrorContains "RB04"

    // RB07: MaxStudents > RoomCapacity (Room 4 capacity = 2)
    BusinessService.createClass "C-RB07" "Test" 1 1 4 4 (DateTime(2026,12,10)) (DateTime(2027,2,10)) 10 quanly.Username
    |> assertErrorContains "RB07"

    // RB05: Teacher 1 conflict with IELTS-K01
    BusinessService.createClass "C-RB05" "Test" 1 1 2 2 (DateTime(2026,11,1)) (DateTime(2026,12,20)) 10 quanly.Username
    |> assertErrorContains "RB05"

    // Create Teacher 3 to test RB06 Room 1 conflict
    let _ = BusinessService.createTeacher "GV003" "Cô Hà" "0903" "ha@c.vn" "ThS" "IELTS 8.0" 300000m quanly.Username |> assertOk
    let t3 = BusinessService.getTeachers false |> List.find (fun t -> t.Code = "GV003")
    BusinessService.createClass "C-RB06" "Test" 1 t3.Id 1 2 (DateTime(2026,11,1)) (DateTime(2026,12,20)) 10 quanly.Username
    |> assertErrorContains "RB06"

    // Valid class creation auto-generates sessions matching Course.TotalSessions (Course 1 = 30)
    let _ = BusinessService.createClass "C-OK" "Lớp Hợp Lệ" 1 t3.Id 2 1 (DateTime(2026,12,14)) (DateTime(2027,3,30)) 15 quanly.Username |> assertOk
    let newCls = BusinessService.getClasses() |> List.find (fun c -> c.Code = "C-OK")
    let sessions = BusinessService.getClassSessions newCls.Id
    Assert.Equal(30, sessions.Length)

[<Fact>]
let ``Enrollment RB08 RB09 RB10 and Transfer Preserves Payment History`` () =
    resetDb()
    let quanly = BusinessService.login "quanly" "123456" |> assertOk

    // RB08: Class 3 TOEIC-K05 is full (2/2)
    BusinessService.enrollStudent 1 3 0m quanly.Username |> assertErrorContains "RB08"

    // RB09: Duplicate enrollment (Student 1 already in Class 1)
    BusinessService.enrollStudent 1 1 0m quanly.Username |> assertErrorContains "RB09"

    // RB10: Student 2 in Class 1 (Shift 2) cannot enroll in another Shift 2 overlapping class
    let _ = BusinessService.createTeacher "GV003" "Cô Hà" "0903" "ha@c.vn" "ThS" "IELTS 8.0" 300000m quanly.Username |> assertOk
    let t3 = BusinessService.getTeachers false |> List.find (fun t -> t.Code = "GV003")
    let _ = BusinessService.createClass "C-S2" "Shift 2" 2 t3.Id 3 2 (DateTime(2026,11,1)) (DateTime(2026,12,20)) 10 quanly.Username |> assertOk
    let cs2 = BusinessService.getClasses() |> List.find (fun c -> c.Code = "C-S2")
    BusinessService.enrollStudent 2 cs2.Id 0m quanly.Username |> assertErrorContains "RB10"

    // Transfer request for Student 1 from Class 1 (Paid 4,000,000) to Class 2 (same course)
    let pendingReq = BusinessService.getTransferRequests() |> List.find (fun r -> r.StudentId = 1 && r.Status = "Chờ duyệt")
    let _ = BusinessService.processTransferRequest pendingReq.Id true "Duyệt chuyển lớp" quanly.Username |> assertOk
    let s1Enrs = BusinessService.getEnrollmentsForStudent 1
    let newEnr = s1Enrs |> List.find (fun e -> e.ClassId = 2 && e.Status = EnrollmentStatus.Active)
    Assert.Equal(4000000m, newEnr.PaidAmount)

[<Fact>]
let ``Tuition RB11 RB13 Grading RB14 RB15 RB16 SoftDelete RB17 and Payroll`` () =
    resetDb()
    let quanly = BusinessService.login "quanly" "123456" |> assertOk
    let gvLan = BusinessService.login "gv_lan" "123456" |> assertOk

    // RB11: Overpayment
    BusinessService.createPaymentReceipt 1 99999999m "Tiền mặt" "Test" quanly.Username
    |> assertErrorContains "RB11"

    // RB13: Cancel without reason
    BusinessService.cancelPaymentReceipt 1 "" quanly.Username quanly.Role
    |> assertErrorContains "RB13"

    // RB14: Score out of range
    BusinessService.saveGrades 1 (Some 10.5) (Some 8.0) None None None None "" gvLan.Username gvLan.Role
    |> assertErrorContains "RB14"

    // RB15: Completed class locked -> Unlock with reason -> Teacher can edit
    BusinessService.saveGrades 5 (Some 8.0) (Some 8.0) None None None None "" gvLan.Username gvLan.Role
    |> assertErrorContains "RB15"
    let _ = BusinessService.unlockCompletedClass 4 "Phúc khảo" quanly.Username |> assertOk
    let updated = BusinessService.saveGrades 5 (Some 9.0) (Some 9.0) None None None None "OK" gvLan.Username gvLan.Role |> assertOk
    Assert.Equal(Some 9.0, updated.FinalScore)
    Assert.Equal(Some true, updated.IsPassed)

    // RB17: Soft delete course with classes
    let msg = BusinessService.softDeleteCourse 1 quanly.Username |> assertOk
    Assert.Contains("RB17", msg)

    // Payroll & Filtered Report
    let payroll = BusinessService.getTeacherPayroll()
    Assert.True(payroll |> List.exists (fun p -> p.TeacherCode = "GV001" && p.SessionsTaught >= 3))
    let rep = BusinessService.getRevenueReportByCourseFiltered (Some (DateTime(2026,1,1))) (Some (DateTime(2026,12,31)))
    Assert.True(rep.Length > 0)
