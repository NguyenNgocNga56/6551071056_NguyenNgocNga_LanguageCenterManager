namespace LanguageCenterManager.Services

open System
open Microsoft.Data.Sqlite
open LanguageCenterManager.Models
open LanguageCenterManager.Data

module BusinessService =

    let private getStr (r: SqliteDataReader) (name: string) =
        let ord = r.GetOrdinal(name)
        if r.IsDBNull(ord) then "" else r.GetString(ord)

    let private getInt (r: SqliteDataReader) (name: string) =
        let ord = r.GetOrdinal(name)
        if r.IsDBNull(ord) then 0 else r.GetInt32(ord)

    let private getIntOpt (r: SqliteDataReader) (name: string) =
        let ord = r.GetOrdinal(name)
        if r.IsDBNull(ord) then None else Some (r.GetInt32(ord))

    let private getBool (r: SqliteDataReader) (name: string) =
        getInt r name <> 0

    let private getDec (r: SqliteDataReader) (name: string) =
        let ord = r.GetOrdinal(name)
        if r.IsDBNull(ord) then 0m else Convert.ToDecimal(r.GetDouble(ord))

    let private getFloat (r: SqliteDataReader) (name: string) =
        let ord = r.GetOrdinal(name)
        if r.IsDBNull(ord) then 0.0 else r.GetDouble(ord)

    let private getFloatOpt (r: SqliteDataReader) (name: string) =
        let ord = r.GetOrdinal(name)
        if r.IsDBNull(ord) then None else Some (r.GetDouble(ord))

    let private getBoolOpt (r: SqliteDataReader) (name: string) =
        let ord = r.GetOrdinal(name)
        if r.IsDBNull(ord) then None else Some (r.GetInt32(ord) <> 0)

    let logAudit (username: string) (role: string) (action: string) (entityType: string) (entityId: string) (details: string) =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- """
            INSERT INTO AuditLogs (Username, UserRole, Action, EntityType, EntityId, Details, CreatedAt)
            VALUES (@u, @r, @a, @et, @eid, @d, @dt);
        """
        cmd.Parameters.AddWithValue("@u", username) |> ignore
        cmd.Parameters.AddWithValue("@r", role) |> ignore
        cmd.Parameters.AddWithValue("@a", action) |> ignore
        cmd.Parameters.AddWithValue("@et", entityType) |> ignore
        cmd.Parameters.AddWithValue("@eid", entityId) |> ignore
        cmd.Parameters.AddWithValue("@d", details) |> ignore
        cmd.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")) |> ignore
        cmd.ExecuteNonQuery() |> ignore

    // ======================== AUTH & SYSTEM CONFIG ========================

    let private readUser (r: SqliteDataReader) : UserAccount = {
        Id = getInt r "Id"
        Username = getStr r "Username"
        PasswordHash = getStr r "PasswordHash"
        FullName = getStr r "FullName"
        Email = getStr r "Email"
        Phone = getStr r "Phone"
        Role = getStr r "Role"
        IsActive = getBool r "IsActive"
        LinkedTeacherId = getIntOpt r "LinkedTeacherId"
        LinkedStudentId = getIntOpt r "LinkedStudentId"
        CreatedAt = getStr r "CreatedAt"
    }

    let login (username: string) (password: string) : Result<UserAccount, string> =
        if String.IsNullOrWhiteSpace(username) || String.IsNullOrWhiteSpace(password) then
            Error "Vui lòng nhập đầy đủ Tên đăng nhập và Mật khẩu."
        else
            use conn = Database.getConnection()
            use cmd = conn.CreateCommand()
            cmd.CommandText <- "SELECT * FROM Users WHERE LOWER(Username) = LOWER(@u) LIMIT 1;"
            cmd.Parameters.AddWithValue("@u", username.Trim()) |> ignore
            use reader = cmd.ExecuteReader()
            if not (reader.Read()) then
                Error "Tên đăng nhập không tồn tại."
            else
                let user = readUser reader
                reader.Close()
                if not (Database.verifyPassword password user.PasswordHash) then
                    conn.Close()
                    Error "Mật khẩu không chính xác."
                elif not user.IsActive then
                    conn.Close()
                    // RB02
                    Error "[RB02] Tài khoản đã bị khóa. Vui lòng liên hệ Quản trị viên (Admin)."
                else
                    // Auto-upgrade legacy SHA-256 hash to PBKDF2 on successful login
                    if not (user.PasswordHash.StartsWith("PBKDF2$", StringComparison.Ordinal)) then
                        use upg = conn.CreateCommand()
                        upg.CommandText <- "UPDATE Users SET PasswordHash = @p WHERE Id = @id;"
                        upg.Parameters.AddWithValue("@p", Database.hashPassword password) |> ignore
                        upg.Parameters.AddWithValue("@id", user.Id) |> ignore
                        upg.ExecuteNonQuery() |> ignore
                    conn.Close()
                    logAudit user.Username user.Role "ĐĂNG NHẬP" "User" (string user.Id) "Đăng nhập hệ thống thành công."
                    Ok user

    let changePassword (userId: int) (oldPassword: string) (newPassword: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 4 then
            Error "Mật khẩu mới phải có ít nhất 4 ký tự."
        else
            use conn = Database.getConnection()
            use checkCmd = conn.CreateCommand()
            checkCmd.CommandText <- "SELECT Username, Role, PasswordHash FROM Users WHERE Id = @id;"
            checkCmd.Parameters.AddWithValue("@id", userId) |> ignore
            use r = checkCmd.ExecuteReader()
            if not (r.Read()) then Error "Không tìm thấy tài khoản."
            else
                let uname = r.GetString(0)
                let role = r.GetString(1)
                let currentHash = r.GetString(2)
                if not (Database.verifyPassword oldPassword currentHash) then
                    Error "Mật khẩu hiện tại không đúng."
                else
                    r.Close()
                    use upd = conn.CreateCommand()
                    upd.CommandText <- "UPDATE Users SET PasswordHash = @p WHERE Id = @id;"
                    upd.Parameters.AddWithValue("@p", Database.hashPassword newPassword) |> ignore
                    upd.Parameters.AddWithValue("@id", userId) |> ignore
                    upd.ExecuteNonQuery() |> ignore
                    logAudit uname role "ĐỔI MẬT KHẨU" "User" (string userId) "Người dùng tự đổi mật khẩu."
                    Ok "Đổi mật khẩu thành công!"

    let updatePersonalProfile (userId: int) (fullName: string) (email: string) (phone: string) : Result<UserAccount, string> =
        if String.IsNullOrWhiteSpace(fullName) then Error "Họ tên không được để trống."
        else
            use conn = Database.getConnection()
            use upd = conn.CreateCommand()
            upd.CommandText <- "UPDATE Users SET FullName = @fn, Email = @em, Phone = @ph WHERE Id = @id;"
            upd.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
            upd.Parameters.AddWithValue("@em", email.Trim()) |> ignore
            upd.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
            upd.Parameters.AddWithValue("@id", userId) |> ignore
            upd.ExecuteNonQuery() |> ignore

            use sel = conn.CreateCommand()
            sel.CommandText <- "SELECT * FROM Users WHERE Id = @id;"
            sel.Parameters.AddWithValue("@id", userId) |> ignore
            use r = sel.ExecuteReader()
            if r.Read() then
                let u = readUser r
                r.Close()
                conn.Close()
                logAudit u.Username u.Role "CẬP NHẬT HỒ SƠ" "User" (string u.Id) "Cập nhật thông tin cá nhân."
                Ok u
            else Error "Không tìm thấy tài khoản."

    let getSystemConfig () : SystemConfig =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- "SELECT * FROM SystemConfig WHERE Id = 1;"
        use r = cmd.ExecuteReader()
        if r.Read() then
            {
                Id = 1
                CenterName = getStr r "CenterName"
                Address = getStr r "Address"
                Phone = getStr r "Phone"
                DefaultMaxStudents = getInt r "DefaultMaxStudents"
                PassingScore = getFloat r "PassingScore"
                MaxAbsentPercent = getFloat r "MaxAbsentPercent"
                LogoPath = getStr r "LogoPath"
            }
        else
            {
                Id = 1
                CenterName = "Trung tâm Ngoại ngữ"
                Address = ""
                Phone = ""
                DefaultMaxStudents = 15
                PassingScore = 5.0
                MaxAbsentPercent = 20.0
                LogoPath = ""
            }

    let saveSystemConfig (cfg: SystemConfig) (actorUsername: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(cfg.CenterName) then Error "Tên trung tâm không được để trống."
        elif cfg.PassingScore < 0.0 || cfg.PassingScore > 10.0 then Error "Điểm đạt chuẩn phải từ 0 đến 10."
        elif cfg.MaxAbsentPercent < 0.0 || cfg.MaxAbsentPercent > 100.0 then Error "Tỷ lệ vắng tối đa phải từ 0% đến 100%."
        elif cfg.DefaultMaxStudents <= 0 then Error "Sĩ số mặc định phải lớn hơn 0."
        else
            use conn = Database.getConnection()
            use cmd = conn.CreateCommand()
            cmd.CommandText <- """
                UPDATE SystemConfig
                SET CenterName = @cn, Address = @ad, Phone = @ph, DefaultMaxStudents = @ms, PassingScore = @ps, MaxAbsentPercent = @ma, LogoPath = @lp
                WHERE Id = 1;
            """
            cmd.Parameters.AddWithValue("@cn", cfg.CenterName.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@ad", cfg.Address.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@ph", cfg.Phone.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@ms", cfg.DefaultMaxStudents) |> ignore
            cmd.Parameters.AddWithValue("@ps", cfg.PassingScore) |> ignore
            cmd.Parameters.AddWithValue("@ma", cfg.MaxAbsentPercent) |> ignore
            cmd.Parameters.AddWithValue("@lp", cfg.LogoPath.Trim()) |> ignore
            cmd.ExecuteNonQuery() |> ignore
            logAudit actorUsername Roles.Admin "CẬP NHẬT CẤU HÌNH" "SystemConfig" "1" (sprintf "Điểm chuẩn: %.1f, Vắng tối đa: %.0f%%" cfg.PassingScore cfg.MaxAbsentPercent)
            Ok "Lưu cấu hình hệ thống thành công!"

    // ======================== ADMIN: ACCOUNTS & AUDIT LOG ========================

    let getAllUsers () : UserAccount list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- "SELECT * FROM Users ORDER BY Id;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do yield readUser r ]

    let createUser (username: string) (password: string) (fullName: string) (email: string) (phone: string) (role: string) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(username) || String.IsNullOrWhiteSpace(password) || String.IsNullOrWhiteSpace(fullName) then
            Error "Tên đăng nhập, mật khẩu và họ tên không được để trống."
        else
            use conn = Database.getConnection()
            use chk = conn.CreateCommand()
            chk.CommandText <- "SELECT COUNT(*) FROM Users WHERE LOWER(Username) = LOWER(@u);"
            chk.Parameters.AddWithValue("@u", username.Trim()) |> ignore
            let exists = Convert.ToInt32(chk.ExecuteScalar()) > 0
            if exists then
                // RB01
                Error (sprintf "[RB01] Tên đăng nhập '%s' đã tồn tại trong hệ thống." (username.Trim()))
            else
                use ins = conn.CreateCommand()
                ins.CommandText <- """
                    INSERT INTO Users (Username, PasswordHash, FullName, Email, Phone, Role, IsActive, CreatedAt)
                    VALUES (@u, @p, @fn, @em, @ph, @r, 1, @dt);
                """
                ins.Parameters.AddWithValue("@u", username.Trim()) |> ignore
                ins.Parameters.AddWithValue("@p", Database.hashPassword password) |> ignore
                ins.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
                ins.Parameters.AddWithValue("@em", email.Trim()) |> ignore
                ins.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
                ins.Parameters.AddWithValue("@r", role) |> ignore
                ins.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")) |> ignore
                ins.ExecuteNonQuery() |> ignore
                logAudit actor Roles.Admin "TẠO TÀI KHOẢN" "User" (username.Trim()) (sprintf "Tạo tài khoản %s với vai trò %s" (username.Trim()) role)
                Ok (sprintf "Đã tạo tài khoản '%s' thành công." (username.Trim()))

    let toggleUserLock (userId: int) (actor: string) : Result<string, string> =
        use conn = Database.getConnection()
        use sel = conn.CreateCommand()
        sel.CommandText <- "SELECT Username, IsActive FROM Users WHERE Id = @id;"
        sel.Parameters.AddWithValue("@id", userId) |> ignore
        use r = sel.ExecuteReader()
        if not (r.Read()) then Error "Không tìm thấy tài khoản."
        else
            let uname = r.GetString(0)
            let currentActive = r.GetInt32(1) <> 0
            if uname = actor then Error "Không thể tự khóa tài khoản đang đăng nhập."
            else
                r.Close()
                let newActive = if currentActive then 0 else 1
                use upd = conn.CreateCommand()
                upd.CommandText <- "UPDATE Users SET IsActive = @a WHERE Id = @id;"
                upd.Parameters.AddWithValue("@a", newActive) |> ignore
                upd.Parameters.AddWithValue("@id", userId) |> ignore
                upd.ExecuteNonQuery() |> ignore
                let actionLabel = if newActive = 0 then "KHÓA TÀI KHOẢN" else "MỞ KHÓA TÀI KHOẢN"
                logAudit actor Roles.Admin actionLabel "User" uname (sprintf "%s: %s" actionLabel uname)
                Ok (sprintf "Đã %s '%s'." (if newActive = 0 then "khóa" else "mở khóa") uname)

    let resetUserPassword (userId: int) (newPass: string) (actor: string) : Result<string, string> =
        use conn = Database.getConnection()
        use sel = conn.CreateCommand()
        sel.CommandText <- "SELECT Username FROM Users WHERE Id = @id;"
        sel.Parameters.AddWithValue("@id", userId) |> ignore
        match sel.ExecuteScalar() with
        | null -> Error "Không tìm thấy tài khoản."
        | v ->
            let uname = string v
            use upd = conn.CreateCommand()
            upd.CommandText <- "UPDATE Users SET PasswordHash = @p WHERE Id = @id;"
            upd.Parameters.AddWithValue("@p", Database.hashPassword newPass) |> ignore
            upd.Parameters.AddWithValue("@id", userId) |> ignore
            upd.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Admin "RESET MẬT KHẨU" "User" uname (sprintf "Reset mật khẩu tài khoản %s" uname)
            Ok (sprintf "Đã đặt lại mật khẩu cho '%s' thành '%s'." uname newPass)

    let changeUserRole (userId: int) (newRole: string) (actor: string) : Result<string, string> =
        use conn = Database.getConnection()
        use upd = conn.CreateCommand()
        upd.CommandText <- "UPDATE Users SET Role = @r WHERE Id = @id;"
        upd.Parameters.AddWithValue("@r", newRole) |> ignore
        upd.Parameters.AddWithValue("@id", userId) |> ignore
        upd.ExecuteNonQuery() |> ignore
        logAudit actor Roles.Admin "PHÂN QUYỀN" "User" (string userId) (sprintf "Đổi vai trò sang %s" newRole)
        Ok "Cập nhật vai trò thành công."

    let getAuditLogs () : AuditLogEntry list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- "SELECT * FROM AuditLogs ORDER BY Id DESC LIMIT 200;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                Username = getStr r "Username"
                UserRole = getStr r "UserRole"
                Action = getStr r "Action"
                EntityType = getStr r "EntityType"
                EntityId = getStr r "EntityId"
                Details = getStr r "Details"
                CreatedAt = getStr r "CreatedAt"
            } ]

    // ======================== CATALOG: COURSES, ROOMS, SHIFTS ========================

    let getCourses (includeInactive: bool) : Course list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- if includeInactive then "SELECT * FROM Courses ORDER BY Id;" else "SELECT * FROM Courses WHERE IsActive = 1 ORDER BY Id;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                Code = getStr r "Code"
                Name = getStr r "Name"
                Level = getStr r "Level"
                TuitionFee = getDec r "TuitionFee"
                TotalSessions = getInt r "TotalSessions"
                Description = getStr r "Description"
                IsActive = getBool r "IsActive"
            } ]

    let saveCourse (idOpt: int option) (code: string) (name: string) (level: string) (fee: decimal) (sessions: int) (desc: string) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(code) || String.IsNullOrWhiteSpace(name) then Error "Mã và Tên khóa học không được để trống."
        elif fee <= 0m then Error "Học phí phải lớn hơn 0."
        elif sessions <= 0 then Error "Số buổi học phải lớn hơn 0."
        else
            try
                use conn = Database.getConnection()
                match idOpt with
                | None ->
                    use cmd = conn.CreateCommand()
                    cmd.CommandText <- "INSERT INTO Courses (Code, Name, Level, TuitionFee, TotalSessions, Description, IsActive) VALUES (@c, @n, @l, @f, @s, @d, 1);"
                    cmd.Parameters.AddWithValue("@c", code.Trim().ToUpper()) |> ignore
                    cmd.Parameters.AddWithValue("@n", name.Trim()) |> ignore
                    cmd.Parameters.AddWithValue("@l", level.Trim()) |> ignore
                    cmd.Parameters.AddWithValue("@f", float fee) |> ignore
                    cmd.Parameters.AddWithValue("@s", sessions) |> ignore
                    cmd.Parameters.AddWithValue("@d", desc.Trim()) |> ignore
                    cmd.ExecuteNonQuery() |> ignore
                    logAudit actor Roles.Manager "THÊM KHÓA HỌC" "Course" (code.Trim().ToUpper()) (sprintf "Thêm khóa học %s" (name.Trim()))
                    Ok "Thêm khóa học thành công!"
                | Some id ->
                    use cmd = conn.CreateCommand()
                    cmd.CommandText <- "UPDATE Courses SET Code=@c, Name=@n, Level=@l, TuitionFee=@f, TotalSessions=@s, Description=@d WHERE Id=@id;"
                    cmd.Parameters.AddWithValue("@c", code.Trim().ToUpper()) |> ignore
                    cmd.Parameters.AddWithValue("@n", name.Trim()) |> ignore
                    cmd.Parameters.AddWithValue("@l", level.Trim()) |> ignore
                    cmd.Parameters.AddWithValue("@f", float fee) |> ignore
                    cmd.Parameters.AddWithValue("@s", sessions) |> ignore
                    cmd.Parameters.AddWithValue("@d", desc.Trim()) |> ignore
                    cmd.Parameters.AddWithValue("@id", id) |> ignore
                    cmd.ExecuteNonQuery() |> ignore
                    logAudit actor Roles.Manager "SỬA KHÓA HỌC" "Course" (string id) (sprintf "Cập nhật khóa học %s" (name.Trim()))
                    Ok "Cập nhật khóa học thành công!"
            with ex ->
                Error (sprintf "Lỗi lưu khóa học (có thể trùng mã): %s" ex.Message)

    let softDeleteCourse (courseId: int) (actor: string) : Result<string, string> =
        // RB17
        use conn = Database.getConnection()
        use chk = conn.CreateCommand()
        chk.CommandText <- "SELECT COUNT(*) FROM Classes WHERE CourseId = @id;"
        chk.Parameters.AddWithValue("@id", courseId) |> ignore
        let hasClasses = Convert.ToInt32(chk.ExecuteScalar()) > 0
        if hasClasses then
            use upd = conn.CreateCommand()
            upd.CommandText <- "UPDATE Courses SET IsActive = 0 WHERE Id = @id;"
            upd.Parameters.AddWithValue("@id", courseId) |> ignore
            upd.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Manager "XÓA MỀM KHÓA HỌC" "Course" (string courseId) "Chuyển trạng thái Ngừng hoạt động theo RB17."
            Ok "[RB17] Khóa học đã có lớp phát sinh nên được chuyển sang trạng thái 'Ngừng hoạt động' (Xóa mềm)."
        else
            use del = conn.CreateCommand()
            del.CommandText <- "DELETE FROM Courses WHERE Id = @id;"
            del.Parameters.AddWithValue("@id", courseId) |> ignore
            del.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Manager "XÓA KHÓA HỌC" "Course" (string courseId) "Xóa khóa học chưa có dữ liệu."
            Ok "Đã xóa khóa học."

    let getRooms () : Room list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- "SELECT * FROM Rooms WHERE IsActive = 1 ORDER BY Id;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                Name = getStr r "Name"
                Capacity = getInt r "Capacity"
                Location = getStr r "Location"
                IsActive = getBool r "IsActive"
            } ]

    let addRoom (name: string) (capacity: int) (location: string) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(name) then Error "Tên phòng không được để trống."
        elif capacity <= 0 then Error "Sức chứa phải lớn hơn 0."
        else
            try
                use conn = Database.getConnection()
                use cmd = conn.CreateCommand()
                cmd.CommandText <- "INSERT INTO Rooms (Name, Capacity, Location, IsActive) VALUES (@n, @c, @l, 1);"
                cmd.Parameters.AddWithValue("@n", name.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@c", capacity) |> ignore
                cmd.Parameters.AddWithValue("@l", location.Trim()) |> ignore
                cmd.ExecuteNonQuery() |> ignore
                logAudit actor Roles.Manager "THÊM PHÒNG HỌC" "Room" (name.Trim()) (sprintf "Phòng %s (Sức chứa %d)" (name.Trim()) capacity)
                Ok "Thêm phòng học thành công!"
            with ex ->
                Error (sprintf "Lỗi thêm phòng (có thể trùng tên): %s" ex.Message)

    let updateRoom (id: int) (name: string) (capacity: int) (location: string) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(name) then Error "Tên phòng không được để trống."
        elif capacity <= 0 then Error "Sức chứa phải lớn hơn 0."
        else
            try
                use conn = Database.getConnection()
                use cmd = conn.CreateCommand()
                cmd.CommandText <- "UPDATE Rooms SET Name=@n, Capacity=@c, Location=@l WHERE Id=@id;"
                cmd.Parameters.AddWithValue("@n", name.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@c", capacity) |> ignore
                cmd.Parameters.AddWithValue("@l", location.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@id", id) |> ignore
                cmd.ExecuteNonQuery() |> ignore
                logAudit actor Roles.Manager "SỬA PHÒNG HỌC" "Room" (string id) (sprintf "Cập nhật phòng %s (Sức chứa %d)" (name.Trim()) capacity)
                Ok "Cập nhật phòng học thành công!"
            with ex ->
                Error (sprintf "Lỗi cập nhật phòng: %s" ex.Message)

    let getShifts () : Shift list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- "SELECT * FROM Shifts WHERE IsActive = 1 ORDER BY Id;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                Name = getStr r "Name"
                DaysOfWeek = getStr r "DaysOfWeek"
                TimeRange = getStr r "TimeRange"
                IsActive = getBool r "IsActive"
            } ]

    let addShift (name: string) (days: string) (timeRange: string) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(name) || String.IsNullOrWhiteSpace(days) || String.IsNullOrWhiteSpace(timeRange) then
            Error "Vui lòng nhập đầy đủ Tên ca, Thứ học và Khung giờ."
        else
            use conn = Database.getConnection()
            use cmd = conn.CreateCommand()
            cmd.CommandText <- "INSERT INTO Shifts (Name, DaysOfWeek, TimeRange, IsActive) VALUES (@n, @d, @t, 1);"
            cmd.Parameters.AddWithValue("@n", name.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@d", days.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@t", timeRange.Trim()) |> ignore
            cmd.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Manager "THÊM CA HỌC" "Shift" (name.Trim()) (sprintf "%s (%s %s)" (name.Trim()) days timeRange)
            Ok "Thêm ca học thành công!"

    let updateShift (id: int) (name: string) (days: string) (timeRange: string) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(name) || String.IsNullOrWhiteSpace(days) || String.IsNullOrWhiteSpace(timeRange) then
            Error "Vui lòng nhập đầy đủ Tên ca, Thứ học và Khung giờ."
        else
            use conn = Database.getConnection()
            use cmd = conn.CreateCommand()
            cmd.CommandText <- "UPDATE Shifts SET Name=@n, DaysOfWeek=@d, TimeRange=@t WHERE Id=@id;"
            cmd.Parameters.AddWithValue("@n", name.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@d", days.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@t", timeRange.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@id", id) |> ignore
            cmd.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Manager "SỬA CA HỌC" "Shift" (string id) (sprintf "Cập nhật ca %s (%s %s)" (name.Trim()) days timeRange)
            Ok "Cập nhật ca học thành công!"

    // ======================== TEACHERS & STUDENTS ========================

    let getTeachers (includeInactive: bool) : Teacher list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- if includeInactive then "SELECT * FROM Teachers ORDER BY Id;" else "SELECT * FROM Teachers WHERE IsActive = 1 ORDER BY Id;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                Code = getStr r "Code"
                FullName = getStr r "FullName"
                Phone = getStr r "Phone"
                Email = getStr r "Email"
                Qualification = getStr r "Qualification"
                Certificate = getStr r "Certificate"
                HourlyRate = getDec r "HourlyRate"
                IsActive = getBool r "IsActive"
            } ]

    let createTeacher (code: string) (fullName: string) (phone: string) (email: string) (qual: string) (cert: string) (rate: decimal) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(code) || String.IsNullOrWhiteSpace(fullName) then
            Error "Mã và Họ tên giảng viên không được để trống."
        else
            try
                use conn = Database.getConnection()
                use tx = conn.BeginTransaction()
                let codeClean = code.Trim().ToUpper()
                use cmd = conn.CreateCommand()
                cmd.Transaction <- tx
                cmd.CommandText <- """
                    INSERT INTO Teachers (Code, FullName, Phone, Email, Qualification, Certificate, HourlyRate, IsActive)
                    VALUES (@c, @fn, @ph, @em, @q, @cert, @r, 1);
                    SELECT last_insert_rowid();
                """
                cmd.Parameters.AddWithValue("@c", codeClean) |> ignore
                cmd.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@em", email.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@q", qual.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@cert", cert.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@r", float rate) |> ignore
                let teacherId = Convert.ToInt32(cmd.ExecuteScalar())

                let uname = codeClean.ToLowerInvariant()
                use chk = conn.CreateCommand()
                chk.Transaction <- tx
                chk.CommandText <- "SELECT COUNT(*) FROM Users WHERE LOWER(Username) = LOWER(@u);"
                chk.Parameters.AddWithValue("@u", uname) |> ignore
                if Convert.ToInt32(chk.ExecuteScalar()) = 0 then
                    use ucmd = conn.CreateCommand()
                    ucmd.Transaction <- tx
                    ucmd.CommandText <- """
                        INSERT INTO Users (Username, PasswordHash, FullName, Email, Phone, Role, IsActive, LinkedTeacherId, CreatedAt)
                        VALUES (@u, @p, @fn, @em, @ph, @r, 1, @tid, @dt);
                    """
                    ucmd.Parameters.AddWithValue("@u", uname) |> ignore
                    ucmd.Parameters.AddWithValue("@p", Database.hashPassword "123456") |> ignore
                    ucmd.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
                    ucmd.Parameters.AddWithValue("@em", email.Trim()) |> ignore
                    ucmd.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
                    ucmd.Parameters.AddWithValue("@r", Roles.Teacher) |> ignore
                    ucmd.Parameters.AddWithValue("@tid", teacherId) |> ignore
                    ucmd.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")) |> ignore
                    ucmd.ExecuteNonQuery() |> ignore
                tx.Commit()
                logAudit actor Roles.Manager "THÊM GIẢNG VIÊN" "Teacher" codeClean (sprintf "Thêm giảng viên %s (TK: %s / MK: 123456)" (fullName.Trim()) uname)
                Ok (sprintf "Thêm giảng viên thành công! Tài khoản đăng nhập: %s (MK: 123456)" uname)
            with ex ->
                Error (sprintf "Lỗi thêm giảng viên (có thể trùng mã): %s" ex.Message)

    let updateTeacher (id: int) (fullName: string) (phone: string) (email: string) (qual: string) (cert: string) (rate: decimal) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(fullName) then Error "Họ tên giảng viên không được để trống."
        elif rate < 0m then Error "Mức lương/giờ không được âm."
        else
            use conn = Database.getConnection()
            use tx = conn.BeginTransaction()
            use cmd = conn.CreateCommand()
            cmd.Transaction <- tx
            cmd.CommandText <- """
                UPDATE Teachers
                SET FullName=@fn, Phone=@ph, Email=@em, Qualification=@q, Certificate=@cert, HourlyRate=@r
                WHERE Id=@id;
            """
            cmd.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@em", email.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@q", qual.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@cert", cert.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@r", float rate) |> ignore
            cmd.Parameters.AddWithValue("@id", id) |> ignore
            cmd.ExecuteNonQuery() |> ignore

            use ucmd = conn.CreateCommand()
            ucmd.Transaction <- tx
            ucmd.CommandText <- "UPDATE Users SET FullName=@fn, Phone=@ph, Email=@em WHERE LinkedTeacherId=@id;"
            ucmd.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
            ucmd.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
            ucmd.Parameters.AddWithValue("@em", email.Trim()) |> ignore
            ucmd.Parameters.AddWithValue("@id", id) |> ignore
            ucmd.ExecuteNonQuery() |> ignore
            tx.Commit()
            logAudit actor Roles.Manager "SỬA GIẢNG VIÊN" "Teacher" (string id) (sprintf "Cập nhật hồ sơ giảng viên %s" (fullName.Trim()))
            Ok "Cập nhật thông tin giảng viên thành công!"

    let softDeleteTeacher (teacherId: int) (actor: string) : Result<string, string> =
        // RB17
        use conn = Database.getConnection()
        use chk = conn.CreateCommand()
        chk.CommandText <- "SELECT COUNT(*) FROM Classes WHERE TeacherId = @id;"
        chk.Parameters.AddWithValue("@id", teacherId) |> ignore
        let hasData = Convert.ToInt32(chk.ExecuteScalar()) > 0
        if hasData then
            use upd = conn.CreateCommand()
            upd.CommandText <- "UPDATE Teachers SET IsActive = 0 WHERE Id = @id;"
            upd.Parameters.AddWithValue("@id", teacherId) |> ignore
            upd.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Manager "XÓA MỀM GIẢNG VIÊN" "Teacher" (string teacherId) "Chuyển trạng thái Đã nghỉ theo RB17."
            Ok "[RB17] Giảng viên đã có lớp giảng dạy nên được chuyển sang trạng thái 'Đã nghỉ' (Xóa mềm)."
        else
            use delU = conn.CreateCommand()
            delU.CommandText <- "DELETE FROM Users WHERE LinkedTeacherId = @id;"
            delU.Parameters.AddWithValue("@id", teacherId) |> ignore
            delU.ExecuteNonQuery() |> ignore
            use del = conn.CreateCommand()
            del.CommandText <- "DELETE FROM Teachers WHERE Id = @id;"
            del.Parameters.AddWithValue("@id", teacherId) |> ignore
            del.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Manager "XÓA GIẢNG VIÊN" "Teacher" (string teacherId) "Xóa giảng viên chưa có dữ liệu."
            Ok "Đã xóa giảng viên."

    let getStudents (includeInactive: bool) : Student list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- if includeInactive then "SELECT * FROM Students ORDER BY Id;" else "SELECT * FROM Students WHERE IsActive = 1 ORDER BY Id;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                Code = getStr r "Code"
                FullName = getStr r "FullName"
                Phone = getStr r "Phone"
                Email = getStr r "Email"
                DateOfBirth = getStr r "DateOfBirth"
                EntryScore = getFloat r "EntryScore"
                IsActive = getBool r "IsActive"
            } ]

    let createStudent (code: string) (fullName: string) (phone: string) (email: string) (dob: string) (entryScore: float) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(code) || String.IsNullOrWhiteSpace(fullName) then
            Error "Mã và Họ tên học viên không được để trống."
        elif entryScore < 0.0 || entryScore > 10.0 then
            Error "[RB14] Điểm đầu vào phải từ 0.0 đến 10.0."
        else
            try
                use conn = Database.getConnection()
                use tx = conn.BeginTransaction()
                let codeClean = code.Trim().ToUpper()
                use cmd = conn.CreateCommand()
                cmd.Transaction <- tx
                cmd.CommandText <- """
                    INSERT INTO Students (Code, FullName, Phone, Email, DateOfBirth, EntryScore, IsActive)
                    VALUES (@c, @fn, @ph, @em, @dob, @es, 1);
                    SELECT last_insert_rowid();
                """
                cmd.Parameters.AddWithValue("@c", codeClean) |> ignore
                cmd.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@em", email.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@dob", dob.Trim()) |> ignore
                cmd.Parameters.AddWithValue("@es", entryScore) |> ignore
                let studentId = Convert.ToInt32(cmd.ExecuteScalar())

                let uname = codeClean.ToLowerInvariant()
                use chk = conn.CreateCommand()
                chk.Transaction <- tx
                chk.CommandText <- "SELECT COUNT(*) FROM Users WHERE LOWER(Username) = LOWER(@u);"
                chk.Parameters.AddWithValue("@u", uname) |> ignore
                if Convert.ToInt32(chk.ExecuteScalar()) = 0 then
                    use ucmd = conn.CreateCommand()
                    ucmd.Transaction <- tx
                    ucmd.CommandText <- """
                        INSERT INTO Users (Username, PasswordHash, FullName, Email, Phone, Role, IsActive, LinkedStudentId, CreatedAt)
                        VALUES (@u, @p, @fn, @em, @ph, @r, 1, @sid, @dt);
                    """
                    ucmd.Parameters.AddWithValue("@u", uname) |> ignore
                    ucmd.Parameters.AddWithValue("@p", Database.hashPassword "123456") |> ignore
                    ucmd.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
                    ucmd.Parameters.AddWithValue("@em", email.Trim()) |> ignore
                    ucmd.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
                    ucmd.Parameters.AddWithValue("@r", Roles.Student) |> ignore
                    ucmd.Parameters.AddWithValue("@sid", studentId) |> ignore
                    ucmd.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")) |> ignore
                    ucmd.ExecuteNonQuery() |> ignore
                tx.Commit()
                logAudit actor Roles.Manager "THÊM HỌC VIÊN" "Student" codeClean (sprintf "Thêm học viên %s (TK: %s / MK: 123456)" (fullName.Trim()) uname)
                Ok (sprintf "Thêm học viên thành công! Tài khoản: %s (MK: 123456)" uname)
            with ex ->
                Error (sprintf "Lỗi thêm học viên (có thể trùng mã): %s" ex.Message)

    let updateStudent (id: int) (fullName: string) (phone: string) (email: string) (dob: string) (entryScore: float) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(fullName) then Error "Họ tên học viên không được để trống."
        elif entryScore < 0.0 || entryScore > 10.0 then Error "[RB14] Điểm đầu vào phải từ 0.0 đến 10.0."
        else
            use conn = Database.getConnection()
            use tx = conn.BeginTransaction()
            use cmd = conn.CreateCommand()
            cmd.Transaction <- tx
            cmd.CommandText <- """
                UPDATE Students
                SET FullName=@fn, Phone=@ph, Email=@em, DateOfBirth=@dob, EntryScore=@es
                WHERE Id=@id;
            """
            cmd.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@em", email.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@dob", dob.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@es", entryScore) |> ignore
            cmd.Parameters.AddWithValue("@id", id) |> ignore
            cmd.ExecuteNonQuery() |> ignore

            use ucmd = conn.CreateCommand()
            ucmd.Transaction <- tx
            ucmd.CommandText <- "UPDATE Users SET FullName=@fn, Phone=@ph, Email=@em WHERE LinkedStudentId=@id;"
            ucmd.Parameters.AddWithValue("@fn", fullName.Trim()) |> ignore
            ucmd.Parameters.AddWithValue("@ph", phone.Trim()) |> ignore
            ucmd.Parameters.AddWithValue("@em", email.Trim()) |> ignore
            ucmd.Parameters.AddWithValue("@id", id) |> ignore
            ucmd.ExecuteNonQuery() |> ignore
            tx.Commit()
            logAudit actor Roles.Manager "SỬA HỌC VIÊN" "Student" (string id) (sprintf "Cập nhật hồ sơ học viên %s" (fullName.Trim()))
            Ok "Cập nhật thông tin học viên thành công!"

    let softDeleteStudent (studentId: int) (actor: string) : Result<string, string> =
        // RB17
        use conn = Database.getConnection()
        use chk = conn.CreateCommand()
        chk.CommandText <- "SELECT COUNT(*) FROM Enrollments WHERE StudentId = @id;"
        chk.Parameters.AddWithValue("@id", studentId) |> ignore
        let hasData = Convert.ToInt32(chk.ExecuteScalar()) > 0
        if hasData then
            use upd = conn.CreateCommand()
            upd.CommandText <- "UPDATE Students SET IsActive = 0 WHERE Id = @id;"
            upd.Parameters.AddWithValue("@id", studentId) |> ignore
            upd.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Manager "XÓA MỀM HỌC VIÊN" "Student" (string studentId) "Chuyển trạng thái Ngừng học theo RB17."
            Ok "[RB17] Học viên đã có lịch sử ghi danh/học phí nên được chuyển sang 'Ngừng học' (Xóa mềm)."
        else
            use delU = conn.CreateCommand()
            delU.CommandText <- "DELETE FROM Users WHERE LinkedStudentId = @id;"
            delU.Parameters.AddWithValue("@id", studentId) |> ignore
            delU.ExecuteNonQuery() |> ignore
            use del = conn.CreateCommand()
            del.CommandText <- "DELETE FROM Students WHERE Id = @id;"
            del.Parameters.AddWithValue("@id", studentId) |> ignore
            del.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Manager "XÓA HỌC VIÊN" "Student" (string studentId) "Xóa học viên chưa có dữ liệu."
            Ok "Đã xóa học viên."

    // ======================== CLASSES & SCHEDULING (RB04 - RB07, RB15) ========================

    let private classSelectSql = """
SELECT c.Id, c.Code, c.Name, c.CourseId, co.Name AS CourseName, co.TuitionFee, co.TotalSessions,
       c.TeacherId, t.FullName AS TeacherName, c.RoomId, rm.Name AS RoomName, rm.Capacity AS RoomCapacity,
       c.ShiftId, sh.Name AS ShiftName, sh.DaysOfWeek, sh.TimeRange,
       c.StartDate, c.EndDate, c.MaxStudents, c.Status, c.IsUnlockedForEdit, c.UnlockReason,
       (SELECT COUNT(*) FROM Enrollments e WHERE e.ClassId = c.Id AND e.Status = 'Đang học') AS CurrentStudents
FROM Classes c
JOIN Courses co ON c.CourseId = co.Id
JOIN Teachers t ON c.TeacherId = t.Id
JOIN Rooms rm ON c.RoomId = rm.Id
JOIN Shifts sh ON c.ShiftId = sh.Id
"""

    let private readClassInfo (r: SqliteDataReader) : ClassInfo = {
        Id = getInt r "Id"
        Code = getStr r "Code"
        Name = getStr r "Name"
        CourseId = getInt r "CourseId"
        CourseName = getStr r "CourseName"
        TuitionFee = getDec r "TuitionFee"
        TotalSessions = getInt r "TotalSessions"
        TeacherId = getInt r "TeacherId"
        TeacherName = getStr r "TeacherName"
        RoomId = getInt r "RoomId"
        RoomName = getStr r "RoomName"
        RoomCapacity = getInt r "RoomCapacity"
        ShiftId = getInt r "ShiftId"
        ShiftName = getStr r "ShiftName"
        DaysOfWeek = getStr r "DaysOfWeek"
        TimeRange = getStr r "TimeRange"
        StartDate = getStr r "StartDate"
        EndDate = getStr r "EndDate"
        MaxStudents = getInt r "MaxStudents"
        CurrentStudents = getInt r "CurrentStudents"
        Status = getStr r "Status"
        IsUnlockedForEdit = getBool r "IsUnlockedForEdit"
        UnlockReason = getStr r "UnlockReason"
    }

    let getClasses () : ClassInfo list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- classSelectSql + " ORDER BY c.Id DESC;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do yield readClassInfo r ]

    let getClassesForTeacher (teacherId: int) : ClassInfo list =
        // RB03
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- classSelectSql + " WHERE c.TeacherId = @tid ORDER BY c.Id DESC;"
        cmd.Parameters.AddWithValue("@tid", teacherId) |> ignore
        use r = cmd.ExecuteReader()
        [ while r.Read() do yield readClassInfo r ]

    let private datesOverlap (s1: string) (e1: string) (s2: string) (e2: string) =
        s1 <= e2 && s2 <= e1

    let private daysOverlap (d1: string) (d2: string) =
        let tokens (s: string) =
            s.Split([|'-'; ','; ' '|], StringSplitOptions.RemoveEmptyEntries)
            |> Array.map (fun x -> x.Trim().ToUpperInvariant())
            |> Set.ofArray
        not (Set.intersect (tokens d1) (tokens d2) |> Set.isEmpty)

    let createClass (code: string) (name: string) (courseId: int) (teacherId: int) (roomId: int) (shiftId: int) (startDate: DateTime) (endDate: DateTime) (maxStudents: int) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(code) || String.IsNullOrWhiteSpace(name) then
            Error "Mã lớp và Tên lớp không được để trống."
        elif endDate <= startDate then
            // RB04
            Error "[RB04] Ngày kết thúc lớp học phải lớn hơn Ngày khai giảng."
        elif maxStudents <= 0 then
            Error "Sĩ số tối đa phải lớn hơn 0."
        else
            use conn = Database.getConnection()
            // Check room capacity (RB07)
            use rCmd = conn.CreateCommand()
            rCmd.CommandText <- "SELECT Name, Capacity FROM Rooms WHERE Id = @rid;"
            rCmd.Parameters.AddWithValue("@rid", roomId) |> ignore
            use rr = rCmd.ExecuteReader()
            if not (rr.Read()) then Error "Phòng học không tồn tại."
            else
                let roomName = rr.GetString(0)
                let roomCap = rr.GetInt32(1)
                rr.Close()
                if maxStudents > roomCap then
                    // RB07
                    Error (sprintf "[RB07] Sĩ số tối đa (%d) vượt quá sức chứa của phòng %s (%d chỗ)." maxStudents roomName roomCap)
                else
                    // Get target shift info
                    use sCmd = conn.CreateCommand()
                    sCmd.CommandText <- "SELECT DaysOfWeek, TimeRange FROM Shifts WHERE Id = @sid;"
                    sCmd.Parameters.AddWithValue("@sid", shiftId) |> ignore
                    use sr = sCmd.ExecuteReader()
                    if not (sr.Read()) then Error "Ca học không tồn tại."
                    else
                        let targetDays = sr.GetString(0)
                        let targetTime = sr.GetString(1)
                        sr.Close()

                        let sStr = startDate.ToString("yyyy-MM-dd")
                        let eStr = endDate.ToString("yyyy-MM-dd")

                        // Check conflicts against active classes (Status <> 'Đã kết thúc')
                        let existingClasses = getClasses() |> List.filter (fun c -> c.Status <> ClassStatus.Completed)

                        let teacherConflict =
                            existingClasses
                            |> List.tryFind (fun c ->
                                c.TeacherId = teacherId &&
                                c.TimeRange = targetTime &&
                                daysOverlap c.DaysOfWeek targetDays &&
                                datesOverlap c.StartDate c.EndDate sStr eStr)

                        match teacherConflict with
                        | Some tc ->
                            // RB05
                            Error (sprintf "[RB05] Trùng lịch Giảng viên! Giảng viên %s đã có lớp '%s' (%s | %s) từ %s đến %s." tc.TeacherName tc.Code tc.DaysOfWeek tc.TimeRange tc.StartDate tc.EndDate)
                        | None ->
                            let roomConflict =
                                existingClasses
                                |> List.tryFind (fun c ->
                                    c.RoomId = roomId &&
                                    c.TimeRange = targetTime &&
                                    daysOverlap c.DaysOfWeek targetDays &&
                                    datesOverlap c.StartDate c.EndDate sStr eStr)

                            match roomConflict with
                            | Some rc ->
                                // RB06
                                Error (sprintf "[RB06] Trùng phòng học! Phòng %s đã có lớp '%s' (%s | %s) từ %s đến %s." rc.RoomName rc.Code rc.DaysOfWeek rc.TimeRange rc.StartDate rc.EndDate)
                            | None ->
                                try
                                    use tx = conn.BeginTransaction()
                                    use ins = conn.CreateCommand()
                                    ins.Transaction <- tx
                                    ins.CommandText <- """
                                        INSERT INTO Classes (Code, Name, CourseId, TeacherId, RoomId, ShiftId, StartDate, EndDate, MaxStudents, Status, IsUnlockedForEdit, UnlockReason)
                                        VALUES (@c, @n, @cid, @tid, @rid, @sid, @sd, @ed, @ms, @st, 0, '');
                                        SELECT last_insert_rowid();
                                    """
                                    ins.Parameters.AddWithValue("@c", code.Trim().ToUpper()) |> ignore
                                    ins.Parameters.AddWithValue("@n", name.Trim()) |> ignore
                                    ins.Parameters.AddWithValue("@cid", courseId) |> ignore
                                    ins.Parameters.AddWithValue("@tid", teacherId) |> ignore
                                    ins.Parameters.AddWithValue("@rid", roomId) |> ignore
                                    ins.Parameters.AddWithValue("@sid", shiftId) |> ignore
                                    ins.Parameters.AddWithValue("@sd", sStr) |> ignore
                                    ins.Parameters.AddWithValue("@ed", eStr) |> ignore
                                    ins.Parameters.AddWithValue("@ms", maxStudents) |> ignore
                                    ins.Parameters.AddWithValue("@st", ClassStatus.Enrolling) |> ignore
                                    let newClassId = Convert.ToInt32(ins.ExecuteScalar())

                                    use coCmd = conn.CreateCommand()
                                    coCmd.Transaction <- tx
                                    coCmd.CommandText <- "SELECT TotalSessions FROM Courses WHERE Id = @cid;"
                                    coCmd.Parameters.AddWithValue("@cid", courseId) |> ignore
                                    let totSessions = Convert.ToInt32(coCmd.ExecuteScalar())

                                    Database.generateSessionsForClass conn (Some tx) newClassId sStr targetDays totSessions false
                                    tx.Commit()
                                    logAudit actor Roles.Manager "MỞ LỚP HỌC" "Class" (code.Trim().ToUpper()) (sprintf "Mở lớp %s (%s - %s), tự động sinh %d buổi học" (name.Trim()) sStr eStr totSessions)
                                    Ok (sprintf "Mở lớp '%s' thành công và đã tự động sinh %d buổi học!" (code.Trim().ToUpper()) totSessions)
                                with ex ->
                                    Error (sprintf "Lỗi mở lớp (có thể trùng mã lớp): %s" ex.Message)

    let updateClass (classId: int) (name: string) (courseId: int) (teacherId: int) (roomId: int) (shiftId: int) (startDate: DateTime) (endDate: DateTime) (maxStudents: int) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(name) then Error "Tên lớp không được để trống."
        elif endDate <= startDate then Error "[RB04] Ngày kết thúc lớp học phải lớn hơn Ngày khai giảng."
        elif maxStudents <= 0 then Error "Sĩ số tối đa phải lớn hơn 0."
        else
            use conn = Database.getConnection()
            use rCmd = conn.CreateCommand()
            rCmd.CommandText <- "SELECT Name, Capacity FROM Rooms WHERE Id = @rid;"
            rCmd.Parameters.AddWithValue("@rid", roomId) |> ignore
            use rr = rCmd.ExecuteReader()
            if not (rr.Read()) then Error "Phòng học không tồn tại."
            else
                let roomName = rr.GetString(0)
                let roomCap = rr.GetInt32(1)
                rr.Close()
                if maxStudents > roomCap then
                    Error (sprintf "[RB07] Sĩ số tối đa (%d) vượt quá sức chứa của phòng %s (%d chỗ)." maxStudents roomName roomCap)
                else
                    use sCmd = conn.CreateCommand()
                    sCmd.CommandText <- "SELECT DaysOfWeek, TimeRange FROM Shifts WHERE Id = @sid;"
                    sCmd.Parameters.AddWithValue("@sid", shiftId) |> ignore
                    use sr = sCmd.ExecuteReader()
                    if not (sr.Read()) then Error "Ca học không tồn tại."
                    else
                        let targetDays = sr.GetString(0)
                        let targetTime = sr.GetString(1)
                        sr.Close()

                        let sStr = startDate.ToString("yyyy-MM-dd")
                        let eStr = endDate.ToString("yyyy-MM-dd")
                        let otherClasses = getClasses() |> List.filter (fun c -> c.Id <> classId && c.Status <> ClassStatus.Completed)

                        let teacherConflict =
                            otherClasses |> List.tryFind (fun c -> c.TeacherId = teacherId && c.TimeRange = targetTime && daysOverlap c.DaysOfWeek targetDays && datesOverlap c.StartDate c.EndDate sStr eStr)
                        match teacherConflict with
                        | Some tc -> Error (sprintf "[RB05] Trùng lịch Giảng viên! Giảng viên %s đã có lớp '%s'." tc.TeacherName tc.Code)
                        | None ->
                            let roomConflict =
                                otherClasses |> List.tryFind (fun c -> c.RoomId = roomId && c.TimeRange = targetTime && daysOverlap c.DaysOfWeek targetDays && datesOverlap c.StartDate c.EndDate sStr eStr)
                            match roomConflict with
                            | Some rc -> Error (sprintf "[RB06] Trùng phòng học! Phòng %s đã có lớp '%s'." rc.RoomName rc.Code)
                            | None ->
                                use tx = conn.BeginTransaction()
                                use upd = conn.CreateCommand()
                                upd.Transaction <- tx
                                upd.CommandText <- """
                                    UPDATE Classes
                                    SET Name=@n, CourseId=@cid, TeacherId=@tid, RoomId=@rid, ShiftId=@sid, StartDate=@sd, EndDate=@ed, MaxStudents=@ms
                                    WHERE Id=@id;
                                """
                                upd.Parameters.AddWithValue("@n", name.Trim()) |> ignore
                                upd.Parameters.AddWithValue("@cid", courseId) |> ignore
                                upd.Parameters.AddWithValue("@tid", teacherId) |> ignore
                                upd.Parameters.AddWithValue("@rid", roomId) |> ignore
                                upd.Parameters.AddWithValue("@sid", shiftId) |> ignore
                                upd.Parameters.AddWithValue("@sd", sStr) |> ignore
                                upd.Parameters.AddWithValue("@ed", eStr) |> ignore
                                upd.Parameters.AddWithValue("@ms", maxStudents) |> ignore
                                upd.Parameters.AddWithValue("@id", classId) |> ignore
                                upd.ExecuteNonQuery() |> ignore

                                use coCmd = conn.CreateCommand()
                                coCmd.Transaction <- tx
                                coCmd.CommandText <- "SELECT TotalSessions FROM Courses WHERE Id = @cid;"
                                coCmd.Parameters.AddWithValue("@cid", courseId) |> ignore
                                let totSessions = Convert.ToInt32(coCmd.ExecuteScalar())

                                Database.generateSessionsForClass conn (Some tx) classId sStr targetDays totSessions false
                                tx.Commit()
                                logAudit actor Roles.Manager "CẬP NHẬT LỚP HỌC" "Class" (string classId) (sprintf "Cập nhật lớp %s (%s - %s)" (name.Trim()) sStr eStr)
                                Ok "Cập nhật thông tin lớp và tái tạo lịch buổi học thành công!"

    let updateClassStatus (classId: int) (newStatus: string) (actor: string) : Result<string, string> =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- "UPDATE Classes SET Status = @st, IsUnlockedForEdit = 0, UnlockReason = '' WHERE Id = @id;"
        cmd.Parameters.AddWithValue("@st", newStatus) |> ignore
        cmd.Parameters.AddWithValue("@id", classId) |> ignore
        cmd.ExecuteNonQuery() |> ignore
        logAudit actor Roles.Manager "ĐỔI TRẠNG THÁI LỚP" "Class" (string classId) (sprintf "Chuyển trạng thái lớp sang '%s'" newStatus)
        Ok (sprintf "Đã chuyển trạng thái lớp sang '%s'." newStatus)

    let unlockCompletedClass (classId: int) (reason: string) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(reason) then
            Error "[RB15] Bắt buộc nhập lý do mở khóa lớp đã kết thúc."
        else
            use conn = Database.getConnection()
            use cmd = conn.CreateCommand()
            cmd.CommandText <- "UPDATE Classes SET IsUnlockedForEdit = 1, UnlockReason = @rs WHERE Id = @id;"
            cmd.Parameters.AddWithValue("@rs", reason.Trim()) |> ignore
            cmd.Parameters.AddWithValue("@id", classId) |> ignore
            cmd.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Manager "MỞ KHÓA LỚP (RB15)" "Class" (string classId) (sprintf "Mở khóa lớp đã kết thúc. Lý do: %s" (reason.Trim()))
            Ok "[RB15] Đã mở khóa cho phép Giảng viên điểm danh/sửa điểm và ghi Audit Log."

    // ======================== ENROLLMENT & TRANSFER (RB08 - RB10, RB12) ========================

    let private enrollmentSelectSql = """
SELECT e.*, s.Code AS StudentCode, s.FullName AS StudentName,
       c.Code AS ClassCode, c.Name AS ClassName, c.CourseId, co.Name AS CourseName, co.TotalSessions,
       (sh.DaysOfWeek || ' (' || sh.TimeRange || ')') AS ScheduleDisplay,
       rm.Name AS RoomName, t.FullName AS TeacherName,
       (SELECT COUNT(*) FROM Attendances a WHERE a.EnrollmentId = e.Id AND (a.Status = 'Vắng có phép' OR a.Status = 'Vắng không phép')) AS AbsentCount
FROM Enrollments e
JOIN Students s ON e.StudentId = s.Id
JOIN Classes c ON e.ClassId = c.Id
JOIN Courses co ON c.CourseId = co.Id
JOIN Shifts sh ON c.ShiftId = sh.Id
JOIN Rooms rm ON c.RoomId = rm.Id
JOIN Teachers t ON c.TeacherId = t.Id
"""

    let private readEnrollment (r: SqliteDataReader) : Enrollment =
        let finalFee = getDec r "FinalFee"
        let paid = getDec r "PaidAmount"
        let debt = max 0m (finalFee - paid)
        let payStatus =
            if paid <= 0m then PaymentStatus.Unpaid
            elif debt <= 0m then PaymentStatus.Paid
            else PaymentStatus.Partial
        {
            Id = getInt r "Id"
            StudentId = getInt r "StudentId"
            StudentCode = getStr r "StudentCode"
            StudentName = getStr r "StudentName"
            ClassId = getInt r "ClassId"
            ClassCode = getStr r "ClassCode"
            ClassName = getStr r "ClassName"
            CourseId = getInt r "CourseId"
            CourseName = getStr r "CourseName"
            ScheduleDisplay = getStr r "ScheduleDisplay"
            RoomName = getStr r "RoomName"
            TeacherName = getStr r "TeacherName"
            EnrolledAt = getStr r "EnrolledAt"
            Status = getStr r "Status"
            OriginalFee = getDec r "OriginalFee"
            DiscountAmount = getDec r "DiscountAmount"
            FinalFee = finalFee
            PaidAmount = paid
            RemainingDebt = debt
            PaymentStatus = payStatus
            MidtermScore = getFloatOpt r "MidtermScore"
            FinalExamScore = getFloatOpt r "FinalExamScore"
            ListeningScore = getFloatOpt r "ListeningScore"
            SpeakingScore = getFloatOpt r "SpeakingScore"
            ReadingScore = getFloatOpt r "ReadingScore"
            WritingScore = getFloatOpt r "WritingScore"
            FinalScore = getFloatOpt r "FinalScore"
            IsPassed = getBoolOpt r "IsPassed"
            TeacherComment = getStr r "TeacherComment"
            AbsentCount = getInt r "AbsentCount"
            TotalSessions = getInt r "TotalSessions"
        }

    let getEnrollments () : Enrollment list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- enrollmentSelectSql + " ORDER BY e.Id DESC;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do yield readEnrollment r ]

    let getEnrollmentsByClass (classId: int) : Enrollment list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- enrollmentSelectSql + " WHERE e.ClassId = @cid AND e.Status = 'Đang học' ORDER BY s.Code;"
        cmd.Parameters.AddWithValue("@cid", classId) |> ignore
        use r = cmd.ExecuteReader()
        [ while r.Read() do yield readEnrollment r ]

    let getEnrollmentsForStudent (studentId: int) : Enrollment list =
        // RB03
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- enrollmentSelectSql + " WHERE e.StudentId = @sid ORDER BY e.Id DESC;"
        cmd.Parameters.AddWithValue("@sid", studentId) |> ignore
        use r = cmd.ExecuteReader()
        [ while r.Read() do yield readEnrollment r ]

    let enrollStudent (studentId: int) (classId: int) (discountAmount: decimal) (actor: string) : Result<string, string> =
        let targetClassOpt = getClasses() |> List.tryFind (fun c -> c.Id = classId)
        match targetClassOpt with
        | None -> Error "Lớp học không tồn tại."
        | Some targetClass ->
            if targetClass.Status = ClassStatus.Completed then
                Error "Không thể ghi danh vào lớp đã kết thúc."
            elif targetClass.CurrentStudents >= targetClass.MaxStudents then
                // RB08
                Error (sprintf "[RB08] Lớp '%s' đã đầy sĩ số (%d/%d). Không thể ghi danh thêm!" targetClass.Code targetClass.CurrentStudents targetClass.MaxStudents)
            elif discountAmount < 0m || discountAmount > targetClass.TuitionFee then
                // RB12
                Error (sprintf "[RB12] Số tiền giảm giá phải từ 0 đến %.0fđ (Học phí gốc)." targetClass.TuitionFee)
            else
                let studentEnrollments = getEnrollmentsForStudent studentId |> List.filter (fun e -> e.Status = EnrollmentStatus.Active)
                if studentEnrollments |> List.exists (fun e -> e.ClassId = classId) then
                    // RB09
                    Error "[RB09] Học viên đã được ghi danh vào lớp học này rồi."
                else
                    // Check schedule conflict for student (RB10)
                    let activeClasses = getClasses() |> List.filter (fun c -> c.Status <> ClassStatus.Completed)
                    let studentActiveClasses =
                        studentEnrollments
                        |> List.choose (fun e -> activeClasses |> List.tryFind (fun c -> c.Id = e.ClassId))

                    let conflict =
                        studentActiveClasses
                        |> List.tryFind (fun c ->
                            c.TimeRange = targetClass.TimeRange &&
                            daysOverlap c.DaysOfWeek targetClass.DaysOfWeek &&
                            datesOverlap c.StartDate c.EndDate targetClass.StartDate targetClass.EndDate)

                    match conflict with
                    | Some cc ->
                        // RB10
                        Error (sprintf "[RB10] Trùng lịch học viên! Học viên đang học lớp '%s' (%s | %s)." cc.Code cc.DaysOfWeek cc.TimeRange)
                    | None ->
                        let finalFee = targetClass.TuitionFee - discountAmount
                        use conn = Database.getConnection()
                        use ins = conn.CreateCommand()
                        ins.CommandText <- """
                            INSERT INTO Enrollments (StudentId, ClassId, EnrolledAt, Status, OriginalFee, DiscountAmount, FinalFee, PaidAmount)
                            VALUES (@sid, @cid, @dt, @st, @of, @da, @ff, 0);
                        """
                        ins.Parameters.AddWithValue("@sid", studentId) |> ignore
                        ins.Parameters.AddWithValue("@cid", classId) |> ignore
                        ins.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd")) |> ignore
                        ins.Parameters.AddWithValue("@st", EnrollmentStatus.Active) |> ignore
                        ins.Parameters.AddWithValue("@of", float targetClass.TuitionFee) |> ignore
                        ins.Parameters.AddWithValue("@da", float discountAmount) |> ignore
                        ins.Parameters.AddWithValue("@ff", float finalFee) |> ignore
                        ins.ExecuteNonQuery() |> ignore
                        logAudit actor Roles.Manager "GHI DANH" "Enrollment" (sprintf "HV:%d-L:%d" studentId classId) (sprintf "Ghi danh HV #%d vào lớp %s. Thực thu: %.0fđ" studentId targetClass.Code finalFee)
                        Ok (sprintf "Ghi danh thành công vào lớp %s! Công nợ cần đóng: %sđ" targetClass.Code (finalFee.ToString("N0")))

    // ======================== TUITION & RECEIPTS (RB11 - RB13) ========================

    let getReceipts () : PaymentReceipt list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- """
            SELECT p.*, e.StudentId, s.Code AS StudentCode, s.FullName AS StudentName, (c.Code || ' - ' || c.Name) AS ClassName
            FROM PaymentReceipts p
            JOIN Enrollments e ON p.EnrollmentId = e.Id
            JOIN Students s ON e.StudentId = s.Id
            JOIN Classes c ON e.ClassId = c.Id
            ORDER BY p.Id DESC;
        """
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                ReceiptCode = getStr r "ReceiptCode"
                EnrollmentId = getInt r "EnrollmentId"
                StudentId = getInt r "StudentId"
                StudentCode = getStr r "StudentCode"
                StudentName = getStr r "StudentName"
                ClassName = getStr r "ClassName"
                Amount = getDec r "Amount"
                PaymentMethod = getStr r "PaymentMethod"
                PaymentDate = getStr r "PaymentDate"
                CreatedBy = getStr r "CreatedBy"
                Note = getStr r "Note"
                IsCancelled = getBool r "IsCancelled"
                CancelReason = getStr r "CancelReason"
            } ]

    let getReceiptsForStudent (studentId: int) : PaymentReceipt list =
        // RB03
        getReceipts() |> List.filter (fun p -> p.StudentId = studentId)

    let createPaymentReceipt (enrollmentId: int) (amount: decimal) (paymentMethod: string) (note: string) (actor: string) : Result<string, string> =
        let enrOpt = getEnrollments() |> List.tryFind (fun e -> e.Id = enrollmentId)
        match enrOpt with
        | None -> Error "Không tìm thấy hồ sơ ghi danh."
        | Some enr ->
            if amount <= 0m then
                // RB11
                Error "[RB11] Số tiền đóng phải lớn hơn 0."
            elif amount > enr.RemainingDebt then
                // RB11
                Error (sprintf "[RB11] Số tiền đóng (%sđ) không được vượt quá công nợ còn lại (%sđ)." (amount.ToString("N0")) (enr.RemainingDebt.ToString("N0")))
            else
                let code = sprintf "PT-%s-%04d" (DateTime.Now.ToString("yyyyMMdd")) (Random().Next(1000, 9999))
                use conn = Database.getConnection()
                use tx = conn.BeginTransaction()
                use ins = conn.CreateCommand()
                ins.Transaction <- tx
                ins.CommandText <- """
                    INSERT INTO PaymentReceipts (ReceiptCode, EnrollmentId, Amount, PaymentMethod, PaymentDate, CreatedBy, Note, IsCancelled, CancelReason)
                    VALUES (@rc, @eid, @amt, @pm, @pd, @cb, @nt, 0, '');
                """
                ins.Parameters.AddWithValue("@rc", code) |> ignore
                ins.Parameters.AddWithValue("@eid", enrollmentId) |> ignore
                ins.Parameters.AddWithValue("@amt", float amount) |> ignore
                ins.Parameters.AddWithValue("@pm", paymentMethod) |> ignore
                ins.Parameters.AddWithValue("@pd", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")) |> ignore
                ins.Parameters.AddWithValue("@cb", actor) |> ignore
                ins.Parameters.AddWithValue("@nt", note.Trim()) |> ignore
                ins.ExecuteNonQuery() |> ignore

                use upd = conn.CreateCommand()
                upd.Transaction <- tx
                upd.CommandText <- "UPDATE Enrollments SET PaidAmount = PaidAmount + @amt WHERE Id = @eid;"
                upd.Parameters.AddWithValue("@amt", float amount) |> ignore
                upd.Parameters.AddWithValue("@eid", enrollmentId) |> ignore
                upd.ExecuteNonQuery() |> ignore
                tx.Commit()

                logAudit actor Roles.Manager "LẬP PHIẾU THU" "PaymentReceipt" code (sprintf "Thu %sđ của HV %s (%s)" (amount.ToString("N0")) enr.StudentName enr.ClassCode)
                Ok (sprintf "Lập phiếu thu %s thành công! Đã thu %sđ." code (amount.ToString("N0")))

    let cancelPaymentReceipt (receiptId: int) (reason: string) (actor: string) (actorRole: string) : Result<string, string> =
        // RB13
        if String.IsNullOrWhiteSpace(reason) then
            Error "[RB13] Bắt buộc phải nhập lý do hủy phiếu thu để lưu Audit Log."
        else
            use conn = Database.getConnection()
            use sel = conn.CreateCommand()
            sel.CommandText <- "SELECT ReceiptCode, EnrollmentId, Amount, IsCancelled FROM PaymentReceipts WHERE Id = @id;"
            sel.Parameters.AddWithValue("@id", receiptId) |> ignore
            use r = sel.ExecuteReader()
            if not (r.Read()) then Error "Không tìm thấy phiếu thu."
            else
                let code = r.GetString(0)
                let eid = r.GetInt32(1)
                let amt = r.GetDouble(2)
                let isCancelled = r.GetInt32(3) <> 0
                r.Close()
                if isCancelled then Error "Phiếu thu này đã bị hủy trước đó."
                else
                    use tx = conn.BeginTransaction()
                    use updP = conn.CreateCommand()
                    updP.Transaction <- tx
                    updP.CommandText <- "UPDATE PaymentReceipts SET IsCancelled = 1, CancelReason = @rs WHERE Id = @id;"
                    updP.Parameters.AddWithValue("@rs", reason.Trim()) |> ignore
                    updP.Parameters.AddWithValue("@id", receiptId) |> ignore
                    updP.ExecuteNonQuery() |> ignore

                    use updE = conn.CreateCommand()
                    updE.Transaction <- tx
                    updE.CommandText <- "UPDATE Enrollments SET PaidAmount = MAX(0, PaidAmount - @amt) WHERE Id = @eid;"
                    updE.Parameters.AddWithValue("@amt", amt) |> ignore
                    updE.Parameters.AddWithValue("@eid", eid) |> ignore
                    updE.ExecuteNonQuery() |> ignore
                    tx.Commit()

                    logAudit actor actorRole "HỦY PHIẾU THU" "PaymentReceipt" code (sprintf "Hủy phiếu %s (%sđ). Lý do: %s" code (amt.ToString("N0")) (reason.Trim()))
                    Ok (sprintf "[RB13] Đã hủy phiếu thu %s và hoàn lại công nợ. Đã ghi Audit Log." code)

    // ======================== ATTENDANCE & GRADING (RB14 - RB16) ========================

    let getAttendanceForClassSession (classId: int) (sessionNumber: int) (sessionDate: string) : AttendanceRecord list =
        let enrollments = getEnrollmentsByClass classId
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- "SELECT * FROM Attendances WHERE ClassId = @cid AND SessionNumber = @sn;"
        cmd.Parameters.AddWithValue("@cid", classId) |> ignore
        cmd.Parameters.AddWithValue("@sn", sessionNumber) |> ignore
        use r = cmd.ExecuteReader()
        let existingMap =
            [ while r.Read() do
                let eid = getInt r "EnrollmentId"
                yield eid, (getInt r "Id", getStr r "Status", getStr r "Note", getStr r "SessionDate") ]
            |> Map.ofList

        enrollments
        |> List.map (fun e ->
            match existingMap.TryFind e.Id with
            | Some (aid, st, nt, dt) ->
                { Id = aid; EnrollmentId = e.Id; StudentId = e.StudentId; StudentCode = e.StudentCode; StudentName = e.StudentName; ClassId = classId; SessionDate = dt; SessionNumber = sessionNumber; Status = st; Note = nt }
            | None ->
                { Id = 0; EnrollmentId = e.Id; StudentId = e.StudentId; StudentCode = e.StudentCode; StudentName = e.StudentName; ClassId = classId; SessionDate = sessionDate; SessionNumber = sessionNumber; Status = AttendanceStatus.Present; Note = "" })

    let saveAttendanceBatch (classId: int) (sessionNumber: int) (sessionDate: string) (records: AttendanceRecord list) (actor: string) (actorRole: string) : Result<string, string> =
        let clsOpt = getClasses() |> List.tryFind (fun c -> c.Id = classId)
        match clsOpt with
        | None -> Error "Lớp học không tồn tại."
        | Some cls ->
            if cls.Status = ClassStatus.Completed && not cls.IsUnlockedForEdit && actorRole = Roles.Teacher then
                // RB15
                Error (sprintf "[RB15] Lớp '%s' đã ở trạng thái 'Đã kết thúc'. Giảng viên không được phép điểm danh (trừ khi Quản lý mở khóa)!" cls.Code)
            else
                use conn = Database.getConnection()
                use tx = conn.BeginTransaction()
                for recItem in records do
                    use cmd = conn.CreateCommand()
                    cmd.Transaction <- tx
                    cmd.CommandText <- """
                        INSERT INTO Attendances (EnrollmentId, ClassId, SessionDate, SessionNumber, Status, Note)
                        VALUES (@eid, @cid, @sd, @sn, @st, @nt)
                        ON CONFLICT(EnrollmentId, SessionNumber) DO UPDATE SET
                            SessionDate = excluded.SessionDate,
                            Status = excluded.Status,
                            Note = excluded.Note;
                    """
                    cmd.Parameters.AddWithValue("@eid", recItem.EnrollmentId) |> ignore
                    cmd.Parameters.AddWithValue("@cid", classId) |> ignore
                    cmd.Parameters.AddWithValue("@sd", sessionDate) |> ignore
                    cmd.Parameters.AddWithValue("@sn", sessionNumber) |> ignore
                    cmd.Parameters.AddWithValue("@st", recItem.Status) |> ignore
                    cmd.Parameters.AddWithValue("@nt", recItem.Note) |> ignore
                    cmd.ExecuteNonQuery() |> ignore
                tx.Commit()
                logAudit actor actorRole "ĐIỂM DANH" "Class" cls.Code (sprintf "Điểm danh buổi %d (%s) lớp %s (%d HV)" sessionNumber sessionDate cls.Code records.Length)
                Ok (sprintf "Đã lưu điểm danh Buổi %d cho lớp %s!" sessionNumber cls.Code)

    let getAttendanceHistoryForStudent (studentId: int) : AttendanceRecord list =
        // RB03
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- """
            SELECT a.*, e.StudentId, s.Code AS StudentCode, s.FullName AS StudentName
            FROM Attendances a
            JOIN Enrollments e ON a.EnrollmentId = e.Id
            JOIN Students s ON e.StudentId = s.Id
            WHERE e.StudentId = @sid
            ORDER BY a.SessionDate DESC, a.SessionNumber DESC;
        """
        cmd.Parameters.AddWithValue("@sid", studentId) |> ignore
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                EnrollmentId = getInt r "EnrollmentId"
                StudentId = getInt r "StudentId"
                StudentCode = getStr r "StudentCode"
                StudentName = getStr r "StudentName"
                ClassId = getInt r "ClassId"
                SessionDate = getStr r "SessionDate"
                SessionNumber = getInt r "SessionNumber"
                Status = getStr r "Status"
                Note = getStr r "Note"
            } ]

    let private validateScore (label: string) (v: float option) : Result<unit, string> =
        match v with
        | None -> Ok ()
        | Some x when x < 0.0 || x > 10.0 -> Error (sprintf "[RB14] Điểm %s (%.1f) phải nằm trong thang điểm 0.0 - 10.0." label x)
        | Some _ -> Ok ()

    let saveGrades (enrollmentId: int) (mid: float option) (fin: float option) (lis: float option) (spk: float option) (rd: float option) (wr: float option) (comment: string) (actor: string) (actorRole: string) : Result<Enrollment, string> =
        let enrOpt = getEnrollments() |> List.tryFind (fun e -> e.Id = enrollmentId)
        match enrOpt with
        | None -> Error "Không tìm thấy hồ sơ ghi danh."
        | Some enr ->
            let clsOpt = getClasses() |> List.tryFind (fun c -> c.Id = enr.ClassId)
            match clsOpt with
            | Some cls when cls.Status = ClassStatus.Completed && not cls.IsUnlockedForEdit && actorRole = Roles.Teacher ->
                // RB15
                Error (sprintf "[RB15] Lớp '%s' đã ở trạng thái 'Đã kết thúc'. Không thể sửa điểm (trừ khi Quản lý mở khóa)!" cls.Code)
            | _ ->
                let checks = [
                    validateScore "Giữa kỳ" mid
                    validateScore "Cuối kỳ" fin
                    validateScore "Nghe" lis
                    validateScore "Nói" spk
                    validateScore "Đọc" rd
                    validateScore "Viết" wr
                ]
                match checks |> List.tryPick (function Error e -> Some e | Ok () -> None) with
                | Some err -> Error err
                | None ->
                    // Auto calculate FinalScore (40% Midterm + 60% FinalExam if present, else average of 4 skills)
                    let skills = [ lis; spk; rd; wr ] |> List.choose id
                    let finalScoreOpt =
                        match mid, fin with
                        | Some m, Some f -> Some (Math.Round(m * 0.4 + f * 0.6, 2))
                        | _ when not skills.IsEmpty -> Some (Math.Round(List.average skills, 2))
                        | Some m, None -> Some m
                        | None, Some f -> Some f
                        | _ -> None

                    // RB16: FinalScore >= PassingScore AND AbsentRate <= MaxAbsentPercent
                    let cfg = getSystemConfig()
                    let absentRate =
                        if enr.TotalSessions <= 0 then 0.0
                        else (float enr.AbsentCount * 100.0) / float enr.TotalSessions

                    let isPassedOpt =
                        finalScoreOpt
                        |> Option.map (fun fs -> fs >= cfg.PassingScore && absentRate <= cfg.MaxAbsentPercent)

                    use conn = Database.getConnection()
                    use upd = conn.CreateCommand()
                    upd.CommandText <- """
                        UPDATE Enrollments
                        SET MidtermScore=@m, FinalExamScore=@f, ListeningScore=@l, SpeakingScore=@s, ReadingScore=@r, WritingScore=@w,
                            FinalScore=@fs, IsPassed=@ip, TeacherComment=@cm
                        WHERE Id=@id;
                    """
                    let setOpt (name: string) (v: float option) =
                        upd.Parameters.AddWithValue(name, match v with Some x -> box x | None -> box DBNull.Value) |> ignore
                    setOpt "@m" mid
                    setOpt "@f" fin
                    setOpt "@l" lis
                    setOpt "@s" spk
                    setOpt "@r" rd
                    setOpt "@w" wr
                    setOpt "@fs" finalScoreOpt
                    upd.Parameters.AddWithValue("@ip", match isPassedOpt with Some true -> box 1 | Some false -> box 0 | None -> box DBNull.Value) |> ignore
                    upd.Parameters.AddWithValue("@cm", comment.Trim()) |> ignore
                    upd.Parameters.AddWithValue("@id", enrollmentId) |> ignore
                    upd.ExecuteNonQuery() |> ignore

                    logAudit actor actorRole "NHẬP ĐIỂM" "Enrollment" (string enrollmentId) (sprintf "Cập nhật điểm HV %s (%s). Tổng kết: %s" enr.StudentName enr.ClassCode (match finalScoreOpt with Some v -> sprintf "%.2f" v | None -> "-"))
                    match getEnrollments() |> List.tryFind (fun e -> e.Id = enrollmentId) with
                    | Some updated -> Ok updated
                    | None -> Error "Lỗi tải lại điểm."

    // ======================== TRANSFER & RESERVE REQUESTS ========================

    let getTransferRequests () : TransferRequest list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- """
            SELECT tr.*, s.FullName AS StudentName, e.ClassId AS FromClassId,
                   (fc.Code || ' - ' || fc.Name) AS FromClassName,
                   COALESCE(tc.Code || ' - ' || tc.Name, '') AS TargetClassName
            FROM TransferRequests tr
            JOIN Students s ON tr.StudentId = s.Id
            JOIN Enrollments e ON tr.FromEnrollmentId = e.Id
            JOIN Classes fc ON e.ClassId = fc.Id
            LEFT JOIN Classes tc ON tr.TargetClassId = tc.Id
            ORDER BY tr.Id DESC;
        """
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                StudentId = getInt r "StudentId"
                StudentName = getStr r "StudentName"
                FromEnrollmentId = getInt r "FromEnrollmentId"
                FromClassId = getInt r "FromClassId"
                FromClassName = getStr r "FromClassName"
                RequestType = getStr r "RequestType"
                TargetClassId = getIntOpt r "TargetClassId"
                TargetClassName = getStr r "TargetClassName"
                Reason = getStr r "Reason"
                Status = getStr r "Status"
                CreatedAt = getStr r "CreatedAt"
                ProcessedBy = getStr r "ProcessedBy"
                ProcessedNote = getStr r "ProcessedNote"
            } ]

    let createTransferRequest (studentId: int) (fromEnrollmentId: int) (reqType: string) (targetClassIdOpt: int option) (reason: string) (actor: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(reason) then Error "Vui lòng nhập lý do chuyển lớp / bảo lưu."
        elif reqType = "Chuyển lớp" && targetClassIdOpt.IsNone then Error "Vui lòng chọn lớp muốn chuyển đến."
        else
            use conn = Database.getConnection()
            use ins = conn.CreateCommand()
            ins.CommandText <- """
                INSERT INTO TransferRequests (StudentId, FromEnrollmentId, RequestType, TargetClassId, Reason, Status, CreatedAt)
                VALUES (@sid, @feid, @rt, @tcid, @rs, 'Chờ duyệt', @dt);
            """
            ins.Parameters.AddWithValue("@sid", studentId) |> ignore
            ins.Parameters.AddWithValue("@feid", fromEnrollmentId) |> ignore
            ins.Parameters.AddWithValue("@rt", reqType) |> ignore
            ins.Parameters.AddWithValue("@tcid", match targetClassIdOpt with Some id -> box id | None -> box DBNull.Value) |> ignore
            ins.Parameters.AddWithValue("@rs", reason.Trim()) |> ignore
            ins.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")) |> ignore
            ins.ExecuteNonQuery() |> ignore
            logAudit actor Roles.Student "GỬI YÊU CẦU" "TransferRequest" (string fromEnrollmentId) (sprintf "Yêu cầu %s: %s" reqType (reason.Trim()))
            Ok (sprintf "Đã gửi yêu cầu '%s' thành công. Chờ Giáo vụ xét duyệt." reqType)

    let processTransferRequest (requestId: int) (approve: bool) (note: string) (actor: string) : Result<string, string> =
        let reqOpt = getTransferRequests() |> List.tryFind (fun r -> r.Id = requestId)
        match reqOpt with
        | None -> Error "Không tìm thấy yêu cầu."
        | Some req ->
            if req.Status <> "Chờ duyệt" then Error "Yêu cầu này đã được xử lý trước đó."
            elif not approve then
                use conn = Database.getConnection()
                use upd = conn.CreateCommand()
                upd.CommandText <- "UPDATE TransferRequests SET Status = 'Từ chối', ProcessedBy = @pb, ProcessedNote = @pn WHERE Id = @id;"
                upd.Parameters.AddWithValue("@pb", actor) |> ignore
                upd.Parameters.AddWithValue("@pn", note.Trim()) |> ignore
                upd.Parameters.AddWithValue("@id", requestId) |> ignore
                upd.ExecuteNonQuery() |> ignore
                logAudit actor Roles.Manager "TỪ CHỐI YÊU CẦU" "TransferRequest" (string requestId) (sprintf "Từ chối yêu cầu %s của %s" req.RequestType req.StudentName)
                Ok "Đã từ chối yêu cầu."
            else
                if req.RequestType = "Bảo lưu" then
                    use conn = Database.getConnection()
                    use tx = conn.BeginTransaction()
                    use u1 = conn.CreateCommand()
                    u1.Transaction <- tx
                    u1.CommandText <- "UPDATE Enrollments SET Status = @st WHERE Id = @eid;"
                    u1.Parameters.AddWithValue("@st", EnrollmentStatus.Reserved) |> ignore
                    u1.Parameters.AddWithValue("@eid", req.FromEnrollmentId) |> ignore
                    u1.ExecuteNonQuery() |> ignore

                    use u2 = conn.CreateCommand()
                    u2.Transaction <- tx
                    u2.CommandText <- "UPDATE TransferRequests SET Status = 'Đã duyệt', ProcessedBy = @pb, ProcessedNote = @pn WHERE Id = @id;"
                    u2.Parameters.AddWithValue("@pb", actor) |> ignore
                    u2.Parameters.AddWithValue("@pn", note.Trim()) |> ignore
                    u2.Parameters.AddWithValue("@id", requestId) |> ignore
                    u2.ExecuteNonQuery() |> ignore
                    tx.Commit()
                    logAudit actor Roles.Manager "DUYỆT BẢO LƯU" "TransferRequest" (string requestId) (sprintf "Duyệt bảo lưu cho HV %s" req.StudentName)
                    Ok (sprintf "Đã duyệt bảo lưu cho học viên %s!" req.StudentName)
                else
                    // Chuyển lớp
                    match req.TargetClassId with
                    | None -> Error "Thiếu thông tin lớp đích."
                    | Some targetClassId ->
                        let allClasses = getClasses()
                        let oldEnrOpt = getEnrollments() |> List.tryFind (fun e -> e.Id = req.FromEnrollmentId)
                        let targetClassOpt = allClasses |> List.tryFind (fun c -> c.Id = targetClassId)
                        match oldEnrOpt, targetClassOpt with
                        | Some oldEnr, Some targetClass ->
                            if targetClass.CourseId <> oldEnr.CourseId then
                                Error "Chỉ được chuyển sang lớp thuộc cùng khóa học."
                            elif targetClass.CurrentStudents >= targetClass.MaxStudents then
                                Error (sprintf "[RB08] Lớp đích '%s' đã đầy sĩ số (%d/%d)." targetClass.Code targetClass.CurrentStudents targetClass.MaxStudents)
                            else
                                use conn = Database.getConnection()
                                use tx = conn.BeginTransaction()
                                // Mark old enrollment transferred
                                use u1 = conn.CreateCommand()
                                u1.Transaction <- tx
                                u1.CommandText <- "UPDATE Enrollments SET Status = @st WHERE Id = @eid;"
                                u1.Parameters.AddWithValue("@st", EnrollmentStatus.Transferred) |> ignore
                                u1.Parameters.AddWithValue("@eid", oldEnr.Id) |> ignore
                                u1.ExecuteNonQuery() |> ignore

                                // Create new enrollment preserving payment history
                                use ins = conn.CreateCommand()
                                ins.Transaction <- tx
                                ins.CommandText <- """
                                    INSERT INTO Enrollments (StudentId, ClassId, EnrolledAt, Status, OriginalFee, DiscountAmount, FinalFee, PaidAmount)
                                    VALUES (@sid, @cid, @dt, @st, @of, @da, @ff, @pa);
                                """
                                ins.Parameters.AddWithValue("@sid", oldEnr.StudentId) |> ignore
                                ins.Parameters.AddWithValue("@cid", targetClassId) |> ignore
                                ins.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd")) |> ignore
                                ins.Parameters.AddWithValue("@st", EnrollmentStatus.Active) |> ignore
                                ins.Parameters.AddWithValue("@of", float oldEnr.OriginalFee) |> ignore
                                ins.Parameters.AddWithValue("@da", float oldEnr.DiscountAmount) |> ignore
                                ins.Parameters.AddWithValue("@ff", float oldEnr.FinalFee) |> ignore
                                ins.Parameters.AddWithValue("@pa", float oldEnr.PaidAmount) |> ignore
                                ins.ExecuteNonQuery() |> ignore

                                use u2 = conn.CreateCommand()
                                u2.Transaction <- tx
                                u2.CommandText <- "UPDATE TransferRequests SET Status = 'Đã duyệt', ProcessedBy = @pb, ProcessedNote = @pn WHERE Id = @id;"
                                u2.Parameters.AddWithValue("@pb", actor) |> ignore
                                u2.Parameters.AddWithValue("@pn", note.Trim()) |> ignore
                                u2.Parameters.AddWithValue("@id", requestId) |> ignore
                                u2.ExecuteNonQuery() |> ignore
                                tx.Commit()

                                logAudit actor Roles.Manager "DUYỆT CHUYỂN LỚP" "TransferRequest" (string requestId) (sprintf "Chuyển HV %s từ %s sang %s (giữ nguyên học phí đã đóng %sđ)" req.StudentName oldEnr.ClassCode targetClass.Code (oldEnr.PaidAmount.ToString("N0")))
                                Ok (sprintf "Đã chuyển học viên %s sang lớp %s và giữ nguyên lịch sử học phí!" req.StudentName targetClass.Code)
                        | _ -> Error "Không tìm thấy dữ liệu lớp hoặc ghi danh."

    // ======================== REPORTS & STATISTICS ========================

    let getRevenueReportByCourseFiltered (fromDateOpt: DateTime option) (toDateOpt: DateTime option) : RevenueByCourseRow list =
        let courses = getCourses true
        let classes = getClasses()
        let inRange (dateStr: string) =
            match DateTime.TryParse(dateStr) with
            | false, _ -> true
            | true, dt ->
                let okFrom = match fromDateOpt with Some f -> dt.Date >= f.Date | None -> true
                let okTo = match toDateOpt with Some t -> dt.Date <= t.Date | None -> true
                okFrom && okTo
        let enrollments =
            getEnrollments()
            |> List.filter (fun e -> e.Status <> EnrollmentStatus.Transferred && inRange e.EnrolledAt)
        courses
        |> List.map (fun co ->
            let coClasses = classes |> List.filter (fun c -> c.CourseId = co.Id)
            let coEnrs = enrollments |> List.filter (fun e -> e.CourseId = co.Id)
            {
                CourseName = co.Name
                ClassCount = coClasses.Length
                EnrollmentCount = coEnrs.Length
                TotalExpected = coEnrs |> List.sumBy (fun e -> e.FinalFee)
                TotalCollected = coEnrs |> List.sumBy (fun e -> e.PaidAmount)
                TotalDebt = coEnrs |> List.sumBy (fun e -> e.RemainingDebt)
                PassCount = coEnrs |> List.filter (fun e -> e.IsPassed = Some true) |> List.length
                FailCount = coEnrs |> List.filter (fun e -> e.IsPassed = Some false) |> List.length
            })

    let getRevenueReportByCourse () : RevenueByCourseRow list =
        getRevenueReportByCourseFiltered None None

    // ======================== CLASS SESSIONS & TEACHER PAYROLL ========================

    let private readClassSession (r: SqliteDataReader) : ClassSession = {
        Id = getInt r "Id"
        ClassId = getInt r "ClassId"
        ClassCode = getStr r "ClassCode"
        ClassName = getStr r "ClassName"
        TimeRange = getStr r "TimeRange"
        RoomName = getStr r "RoomName"
        TeacherName = getStr r "TeacherName"
        SessionNumber = getInt r "SessionNumber"
        SessionDate = getStr r "SessionDate"
        DayOfWeekLabel = getStr r "DayOfWeekLabel"
        Status = getStr r "Status"
    }

    let getClassSessions (classId: int) : ClassSession list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- """
            SELECT cs.*, c.Code AS ClassCode, c.Name AS ClassName, sh.TimeRange, rm.Name AS RoomName, t.FullName AS TeacherName
            FROM ClassSessions cs
            JOIN Classes c ON cs.ClassId = c.Id
            JOIN Shifts sh ON c.ShiftId = sh.Id
            JOIN Rooms rm ON c.RoomId = rm.Id
            JOIN Teachers t ON c.TeacherId = t.Id
            WHERE cs.ClassId = @cid
            ORDER BY cs.SessionNumber;
        """
        cmd.Parameters.AddWithValue("@cid", classId) |> ignore
        use r = cmd.ExecuteReader()
        [ while r.Read() do yield readClassSession r ]

    let getSessionsForTeacher (teacherId: int) : ClassSession list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- """
            SELECT cs.*, c.Code AS ClassCode, c.Name AS ClassName, sh.TimeRange, rm.Name AS RoomName, t.FullName AS TeacherName
            FROM ClassSessions cs
            JOIN Classes c ON cs.ClassId = c.Id
            JOIN Shifts sh ON c.ShiftId = sh.Id
            JOIN Rooms rm ON c.RoomId = rm.Id
            JOIN Teachers t ON c.TeacherId = t.Id
            WHERE c.TeacherId = @tid AND c.Status <> 'Đã kết thúc'
            ORDER BY cs.SessionDate, sh.TimeRange;
        """
        cmd.Parameters.AddWithValue("@tid", teacherId) |> ignore
        use r = cmd.ExecuteReader()
        [ while r.Read() do yield readClassSession r ]

    let getSessionsForStudent (studentId: int) : ClassSession list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- """
            SELECT cs.*, c.Code AS ClassCode, c.Name AS ClassName, sh.TimeRange, rm.Name AS RoomName, t.FullName AS TeacherName
            FROM ClassSessions cs
            JOIN Classes c ON cs.ClassId = c.Id
            JOIN Enrollments e ON e.ClassId = c.Id
            JOIN Shifts sh ON c.ShiftId = sh.Id
            JOIN Rooms rm ON c.RoomId = rm.Id
            JOIN Teachers t ON c.TeacherId = t.Id
            WHERE e.StudentId = @sid AND e.Status = 'Đang học' AND c.Status <> 'Đã kết thúc'
            ORDER BY cs.SessionDate, sh.TimeRange;
        """
        cmd.Parameters.AddWithValue("@sid", studentId) |> ignore
        use r = cmd.ExecuteReader()
        [ while r.Read() do yield readClassSession r ]

    let getTeacherPayroll () : TeacherPayrollRow list =
        let teachers = getTeachers true
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- """
            SELECT c.TeacherId, COUNT(DISTINCT (a.ClassId || '-' || a.SessionNumber)) AS SessionsTaught
            FROM Attendances a
            JOIN Classes c ON a.ClassId = c.Id
            GROUP BY c.TeacherId;
        """
        use r = cmd.ExecuteReader()
        let taughtMap =
            [ while r.Read() do yield r.GetInt32(0), r.GetInt32(1) ]
            |> Map.ofList
        teachers
        |> List.map (fun t ->
            let sessions = taughtMap |> Map.tryFind t.Id |> Option.defaultValue 0
            let hours = float sessions * 1.5
            let total = decimal hours * t.HourlyRate
            {
                TeacherId = t.Id
                TeacherCode = t.Code
                TeacherName = t.FullName
                HourlyRate = t.HourlyRate
                SessionsTaught = sessions
                HoursTaught = hours
                TotalSalary = total
            })

    // ======================== PASSWORD RESET REQUESTS ========================

    let submitPasswordResetRequest (username: string) (contactInfo: string) (reason: string) : Result<string, string> =
        if String.IsNullOrWhiteSpace(username) || String.IsNullOrWhiteSpace(contactInfo) then
            Error "Vui lòng nhập Tên đăng nhập và Email/SĐT liên hệ."
        else
            use conn = Database.getConnection()
            use chk = conn.CreateCommand()
            chk.CommandText <- "SELECT COUNT(*) FROM Users WHERE LOWER(Username) = LOWER(@u);"
            chk.Parameters.AddWithValue("@u", username.Trim()) |> ignore
            if Convert.ToInt32(chk.ExecuteScalar()) = 0 then
                Error "Tên đăng nhập không tồn tại trong hệ thống."
            else
                use ins = conn.CreateCommand()
                ins.CommandText <- """
                    INSERT INTO PasswordResetRequests (Username, ContactInfo, Reason, Status, CreatedAt, ProcessedBy)
                    VALUES (@u, @ci, @rs, 'Chờ duyệt', @dt, '');
                """
                ins.Parameters.AddWithValue("@u", username.Trim()) |> ignore
                ins.Parameters.AddWithValue("@ci", contactInfo.Trim()) |> ignore
                ins.Parameters.AddWithValue("@rs", reason.Trim()) |> ignore
                ins.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")) |> ignore
                ins.ExecuteNonQuery() |> ignore
                conn.Close()
                logAudit (username.Trim()) "Guest" "YÊU CẦU CẤP LẠI MK" "PasswordReset" (username.Trim()) (sprintf "Liên hệ: %s" (contactInfo.Trim()))
                Ok "Đã gửi yêu cầu cấp lại mật khẩu tới Admin! Vui lòng chờ Admin phê duyệt."

    let getPasswordResetRequests () : PasswordResetRequest list =
        use conn = Database.getConnection()
        use cmd = conn.CreateCommand()
        cmd.CommandText <- "SELECT * FROM PasswordResetRequests ORDER BY Id DESC;"
        use r = cmd.ExecuteReader()
        [ while r.Read() do
            yield {
                Id = getInt r "Id"
                Username = getStr r "Username"
                ContactInfo = getStr r "ContactInfo"
                Reason = getStr r "Reason"
                Status = getStr r "Status"
                CreatedAt = getStr r "CreatedAt"
                ProcessedBy = getStr r "ProcessedBy"
            } ]

    let processPasswordResetRequest (requestId: int) (approve: bool) (actor: string) : Result<string, string> =
        use conn = Database.getConnection()
        use sel = conn.CreateCommand()
        sel.CommandText <- "SELECT Username, Status FROM PasswordResetRequests WHERE Id = @id;"
        sel.Parameters.AddWithValue("@id", requestId) |> ignore
        use r = sel.ExecuteReader()
        if not (r.Read()) then Error "Không tìm thấy yêu cầu."
        else
            let uname = r.GetString(0)
            let st = r.GetString(1)
            r.Close()
            if st <> "Chờ duyệt" then Error "Yêu cầu này đã được xử lý trước đó."
            else
                use tx = conn.BeginTransaction()
                if approve then
                    use updU = conn.CreateCommand()
                    updU.Transaction <- tx
                    updU.CommandText <- "UPDATE Users SET PasswordHash = @p WHERE LOWER(Username) = LOWER(@u);"
                    updU.Parameters.AddWithValue("@p", Database.hashPassword "123456") |> ignore
                    updU.Parameters.AddWithValue("@u", uname) |> ignore
                    updU.ExecuteNonQuery() |> ignore

                let newStatus = if approve then "Đã cấp lại (MK: 123456)" else "Từ chối"
                use updR = conn.CreateCommand()
                updR.Transaction <- tx
                updR.CommandText <- "UPDATE PasswordResetRequests SET Status = @st, ProcessedBy = @pb WHERE Id = @id;"
                updR.Parameters.AddWithValue("@st", newStatus) |> ignore
                updR.Parameters.AddWithValue("@pb", actor) |> ignore
                updR.Parameters.AddWithValue("@id", requestId) |> ignore
                updR.ExecuteNonQuery() |> ignore
                tx.Commit()
                conn.Close()

                logAudit actor Roles.Admin (if approve then "DUYỆT CẤP LẠI MK" else "TỪ CHỐI CẤP LẠI MK") "PasswordReset" uname (sprintf "Tài khoản: %s -> %s" uname newStatus)
                Ok (if approve then sprintf "Đã cấp lại mật khẩu mặc định (123456) cho tài khoản '%s'." uname else sprintf "Đã từ chối yêu cầu của '%s'." uname)
