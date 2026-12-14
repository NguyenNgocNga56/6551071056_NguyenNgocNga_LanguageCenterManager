namespace LanguageCenterManager.Data

open System
open System.IO
open System.Security.Cryptography
open System.Text
open Microsoft.Data.Sqlite

module Database =
    let dbFileName = "language_center.db"
    let appDataDir =
        let baseDir = AppContext.BaseDirectory
        let dir =
            if baseDir.Contains("Program Files", StringComparison.OrdinalIgnoreCase) then
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LanguageCenterManager")
            else
                baseDir
        if not (Directory.Exists dir) then Directory.CreateDirectory(dir) |> ignore
        dir
    let dbPath = Path.Combine(appDataDir, dbFileName)
    let connectionString = sprintf "Data Source=%s" dbPath

    let getConnection () =
        let conn = new SqliteConnection(connectionString)
        conn.Open()
        use pragma = conn.CreateCommand()
        pragma.CommandText <- "PRAGMA journal_mode = WAL; PRAGMA busy_timeout = 5000; PRAGMA foreign_keys = ON;"
        pragma.ExecuteNonQuery() |> ignore
        conn

    let hashPassword (password: string) =
        let salt = RandomNumberGenerator.GetBytes(16)
        let hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32)
        sprintf "PBKDF2$%s$%s" (Convert.ToBase64String(salt)) (Convert.ToBase64String(hash))

    let verifyPassword (password: string) (storedHash: string) : bool =
        if storedHash.StartsWith("PBKDF2$", StringComparison.Ordinal) then
            let parts = storedHash.Split('$')
            if parts.Length <> 3 then false
            else
                try
                    let salt = Convert.FromBase64String(parts.[1])
                    let expected = Convert.FromBase64String(parts.[2])
                    let actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, expected.Length)
                    CryptographicOperations.FixedTimeEquals(actual, expected)
                with _ -> false
        else
            use sha = SHA256.Create()
            let bytes = Encoding.UTF8.GetBytes("LCM_Salt_2026:" + password)
            let legacy = Convert.ToHexString(sha.ComputeHash(bytes))
            legacy = storedHash

    let private execNonQuery (conn: SqliteConnection) (sql: string) =
        use cmd = conn.CreateCommand()
        cmd.CommandText <- sql
        cmd.ExecuteNonQuery() |> ignore

    let private execScalarInt (conn: SqliteConnection) (sql: string) =
        use cmd = conn.CreateCommand()
        cmd.CommandText <- sql
        match cmd.ExecuteScalar() with
        | null -> 0
        | :? DBNull -> 0
        | v -> Convert.ToInt32(v)

    let parseDaysOfWeek (daysStr: string) : Set<DayOfWeek> =
        daysStr.Split([|'-'; ','; ' '|], StringSplitOptions.RemoveEmptyEntries)
        |> Array.choose (fun token ->
            match token.Trim().ToUpperInvariant() with
            | "T2" | "2" | "MON" -> Some DayOfWeek.Monday
            | "T3" | "3" | "TUE" -> Some DayOfWeek.Tuesday
            | "T4" | "4" | "WED" -> Some DayOfWeek.Wednesday
            | "T5" | "5" | "THU" -> Some DayOfWeek.Thursday
            | "T6" | "6" | "FRI" -> Some DayOfWeek.Friday
            | "T7" | "7" | "SAT" -> Some DayOfWeek.Saturday
            | "CN" | "SUN" -> Some DayOfWeek.Sunday
            | _ -> None)
        |> Set.ofArray

    let dayOfWeekLabel (d: DayOfWeek) =
        match d with
        | DayOfWeek.Monday -> "Thứ 2"
        | DayOfWeek.Tuesday -> "Thứ 3"
        | DayOfWeek.Wednesday -> "Thứ 4"
        | DayOfWeek.Thursday -> "Thứ 5"
        | DayOfWeek.Friday -> "Thứ 6"
        | DayOfWeek.Saturday -> "Thứ 7"
        | DayOfWeek.Sunday -> "Chủ nhật"
        | _ -> ""

    let generateSessionsForClass (conn: SqliteConnection) (tx: SqliteTransaction option) (classId: int) (startDateStr: string) (daysStr: string) (totalSessions: int) (isCompleted: bool) =
        use delCmd = conn.CreateCommand()
        tx |> Option.iter (fun t -> delCmd.Transaction <- t)
        delCmd.CommandText <- "DELETE FROM ClassSessions WHERE ClassId = @cid;"
        delCmd.Parameters.AddWithValue("@cid", classId) |> ignore
        delCmd.ExecuteNonQuery() |> ignore

        let targetDays =
            let parsed = parseDaysOfWeek daysStr
            if parsed.IsEmpty then set [ DayOfWeek.Monday; DayOfWeek.Wednesday; DayOfWeek.Friday ] else parsed

        let mutable dt =
            match DateTime.TryParse(startDateStr) with
            | true, d -> d
            | _ -> DateTime.Today

        let mutable count = 0
        let mutable guard = 0
        let countToGen = max 1 totalSessions
        while count < countToGen && guard < 1000 do
            if targetDays.Contains(dt.DayOfWeek) then
                count <- count + 1
                let status =
                    if isCompleted then "Đã học"
                    elif dt.Date < DateTime.Today then "Đã học"
                    else "Sắp tới"
                use ins = conn.CreateCommand()
                tx |> Option.iter (fun t -> ins.Transaction <- t)
                ins.CommandText <- """
                    INSERT INTO ClassSessions (ClassId, SessionNumber, SessionDate, DayOfWeekLabel, Status)
                    VALUES (@cid, @sn, @sd, @dl, @st);
                """
                ins.Parameters.AddWithValue("@cid", classId) |> ignore
                ins.Parameters.AddWithValue("@sn", count) |> ignore
                ins.Parameters.AddWithValue("@sd", dt.ToString("yyyy-MM-dd")) |> ignore
                ins.Parameters.AddWithValue("@dl", dayOfWeekLabel dt.DayOfWeek) |> ignore
                ins.Parameters.AddWithValue("@st", status) |> ignore
                ins.ExecuteNonQuery() |> ignore
            dt <- dt.AddDays(1.0)
            guard <- guard + 1

    let private createSchema (conn: SqliteConnection) =
        let sql = """
CREATE TABLE IF NOT EXISTS SystemConfig (
    Id INTEGER PRIMARY KEY CHECK (Id = 1),
    CenterName TEXT NOT NULL,
    Address TEXT NOT NULL,
    Phone TEXT NOT NULL,
    DefaultMaxStudents INTEGER NOT NULL DEFAULT 15,
    PassingScore REAL NOT NULL DEFAULT 5.0,
    MaxAbsentPercent REAL NOT NULL DEFAULT 20.0,
    LogoPath TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS Teachers (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL UNIQUE,
    FullName TEXT NOT NULL,
    Phone TEXT NOT NULL,
    Email TEXT NOT NULL,
    Qualification TEXT NOT NULL,
    Certificate TEXT NOT NULL,
    HourlyRate REAL NOT NULL DEFAULT 0,
    IsActive INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS Students (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL UNIQUE,
    FullName TEXT NOT NULL,
    Phone TEXT NOT NULL,
    Email TEXT NOT NULL,
    DateOfBirth TEXT NOT NULL,
    EntryScore REAL NOT NULL DEFAULT 0,
    IsActive INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS Users (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Username TEXT NOT NULL UNIQUE,
    PasswordHash TEXT NOT NULL,
    FullName TEXT NOT NULL,
    Email TEXT NOT NULL DEFAULT '',
    Phone TEXT NOT NULL DEFAULT '',
    Role TEXT NOT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    LinkedTeacherId INTEGER NULL REFERENCES Teachers(Id),
    LinkedStudentId INTEGER NULL REFERENCES Students(Id),
    CreatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS Courses (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL UNIQUE,
    Name TEXT NOT NULL,
    Level TEXT NOT NULL,
    TuitionFee REAL NOT NULL,
    TotalSessions INTEGER NOT NULL,
    Description TEXT NOT NULL DEFAULT '',
    IsActive INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS Rooms (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL UNIQUE,
    Capacity INTEGER NOT NULL,
    Location TEXT NOT NULL DEFAULT '',
    IsActive INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS Shifts (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL,
    DaysOfWeek TEXT NOT NULL,
    TimeRange TEXT NOT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS Classes (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL UNIQUE,
    Name TEXT NOT NULL,
    CourseId INTEGER NOT NULL REFERENCES Courses(Id),
    TeacherId INTEGER NOT NULL REFERENCES Teachers(Id),
    RoomId INTEGER NOT NULL REFERENCES Rooms(Id),
    ShiftId INTEGER NOT NULL REFERENCES Shifts(Id),
    StartDate TEXT NOT NULL,
    EndDate TEXT NOT NULL,
    MaxStudents INTEGER NOT NULL,
    Status TEXT NOT NULL,
    IsUnlockedForEdit INTEGER NOT NULL DEFAULT 0,
    UnlockReason TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS ClassSessions (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ClassId INTEGER NOT NULL REFERENCES Classes(Id) ON DELETE CASCADE,
    SessionNumber INTEGER NOT NULL,
    SessionDate TEXT NOT NULL,
    DayOfWeekLabel TEXT NOT NULL,
    Status TEXT NOT NULL DEFAULT 'Sắp tới',
    UNIQUE(ClassId, SessionNumber)
);

CREATE TABLE IF NOT EXISTS Enrollments (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    StudentId INTEGER NOT NULL REFERENCES Students(Id),
    ClassId INTEGER NOT NULL REFERENCES Classes(Id),
    EnrolledAt TEXT NOT NULL,
    Status TEXT NOT NULL,
    OriginalFee REAL NOT NULL,
    DiscountAmount REAL NOT NULL DEFAULT 0,
    FinalFee REAL NOT NULL,
    PaidAmount REAL NOT NULL DEFAULT 0,
    MidtermScore REAL NULL,
    FinalExamScore REAL NULL,
    ListeningScore REAL NULL,
    SpeakingScore REAL NULL,
    ReadingScore REAL NULL,
    WritingScore REAL NULL,
    FinalScore REAL NULL,
    IsPassed INTEGER NULL,
    TeacherComment TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS PaymentReceipts (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ReceiptCode TEXT NOT NULL UNIQUE,
    EnrollmentId INTEGER NOT NULL REFERENCES Enrollments(Id),
    Amount REAL NOT NULL,
    PaymentMethod TEXT NOT NULL,
    PaymentDate TEXT NOT NULL,
    CreatedBy TEXT NOT NULL,
    Note TEXT NOT NULL DEFAULT '',
    IsCancelled INTEGER NOT NULL DEFAULT 0,
    CancelReason TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS Attendances (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    EnrollmentId INTEGER NOT NULL REFERENCES Enrollments(Id),
    ClassId INTEGER NOT NULL REFERENCES Classes(Id),
    SessionDate TEXT NOT NULL,
    SessionNumber INTEGER NOT NULL,
    Status TEXT NOT NULL,
    Note TEXT NOT NULL DEFAULT '',
    UNIQUE(EnrollmentId, SessionNumber)
);

CREATE TABLE IF NOT EXISTS TransferRequests (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    StudentId INTEGER NOT NULL REFERENCES Students(Id),
    FromEnrollmentId INTEGER NOT NULL REFERENCES Enrollments(Id),
    RequestType TEXT NOT NULL,
    TargetClassId INTEGER NULL REFERENCES Classes(Id),
    Reason TEXT NOT NULL,
    Status TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    ProcessedBy TEXT NOT NULL DEFAULT '',
    ProcessedNote TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS AuditLogs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Username TEXT NOT NULL,
    UserRole TEXT NOT NULL,
    Action TEXT NOT NULL,
    EntityType TEXT NOT NULL,
    EntityId TEXT NOT NULL,
    Details TEXT NOT NULL,
    CreatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS PasswordResetRequests (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Username TEXT NOT NULL,
    ContactInfo TEXT NOT NULL,
    Reason TEXT NOT NULL,
    Status TEXT NOT NULL DEFAULT 'Chờ duyệt',
    CreatedAt TEXT NOT NULL,
    ProcessedBy TEXT NOT NULL DEFAULT ''
);
"""
        execNonQuery conn sql

    let private seedDemoData (conn: SqliteConnection) =
        if execScalarInt conn "SELECT COUNT(*) FROM Users" > 0 then ()
        else
            let defaultHash = hashPassword "123456"
            let now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")

            execNonQuery conn """
INSERT INTO SystemConfig (Id, CenterName, Address, Phone, DefaultMaxStudents, PassingScore, MaxAbsentPercent)
VALUES (1, 'Trung tâm Ngoại ngữ LG-CM English', '123 Nguyễn Văn Cừ, Q.5, TP.HCM', '028 3838 9999', 15, 5.0, 20.0);

INSERT INTO Teachers (Code, FullName, Phone, Email, Qualification, Certificate, HourlyRate, IsActive) VALUES
('GV001', 'Nguyễn Thị Lan', '0901234567', 'lan.nguyen@center.edu.vn', 'Thạc sĩ Ngôn ngữ Anh', 'IELTS 8.5 / TESOL', 350000, 1),
('GV002', 'Trần Quang Minh', '0907654321', 'minh.tran@center.edu.vn', 'Cử nhân Sư phạm Anh', 'TOEIC 980 / CELTA', 300000, 1);

INSERT INTO Students (Code, FullName, Phone, Email, DateOfBirth, EntryScore, IsActive) VALUES
('HV001', 'Nguyễn Văn An', '0911111111', 'an.nv@gmail.com', '2004-05-12', 5.5, 1),
('HV002', 'Trần Thị Bình', '0922222222', 'binh.tt@gmail.com', '2003-08-20', 4.5, 1),
('HV003', 'Lê Quốc Cường', '0933333333', 'cuong.lq@gmail.com', '2005-01-15', 6.0, 1),
('HV004', 'Phạm Minh Dung', '0944444444', 'dung.pm@gmail.com', '2002-11-03', 5.0, 1),
('HV005', 'Hoàng Gia Hân', '0955555555', 'han.hg@gmail.com', '2004-03-28', 4.0, 1);
"""

            let insertUserSql = """
INSERT INTO Users (Username, PasswordHash, FullName, Email, Phone, Role, IsActive, LinkedTeacherId, LinkedStudentId, CreatedAt)
VALUES (@u, @p, @fn, @em, @ph, @r, @act, @tid, @sid, @dt);
"""
            let addUser (u: string) (fn: string) (em: string) (ph: string) (r: string) (act: int) (tid: int option) (sid: int option) =
                use cmd = conn.CreateCommand()
                cmd.CommandText <- insertUserSql
                cmd.Parameters.AddWithValue("@u", u) |> ignore
                cmd.Parameters.AddWithValue("@p", defaultHash) |> ignore
                cmd.Parameters.AddWithValue("@fn", fn) |> ignore
                cmd.Parameters.AddWithValue("@em", em) |> ignore
                cmd.Parameters.AddWithValue("@ph", ph) |> ignore
                cmd.Parameters.AddWithValue("@r", r) |> ignore
                cmd.Parameters.AddWithValue("@act", act) |> ignore
                cmd.Parameters.AddWithValue("@tid", match tid with Some v -> box v | None -> box DBNull.Value) |> ignore
                cmd.Parameters.AddWithValue("@sid", match sid with Some v -> box v | None -> box DBNull.Value) |> ignore
                cmd.Parameters.AddWithValue("@dt", now) |> ignore
                cmd.ExecuteNonQuery() |> ignore

            addUser "admin" "Quản trị Hệ thống" "admin@center.edu.vn" "0900000001" "Admin" 1 None None
            addUser "quanly" "Lê Thị Mai (Giáo vụ)" "mai.le@center.edu.vn" "0900000002" "QuanLy" 1 None None
            addUser "gv_lan" "Nguyễn Thị Lan" "lan.nguyen@center.edu.vn" "0901234567" "GiangVien" 1 (Some 1) None
            addUser "gv_minh" "Trần Quang Minh" "minh.tran@center.edu.vn" "0907654321" "GiangVien" 1 (Some 2) None
            addUser "hv_an" "Nguyễn Văn An" "an.nv@gmail.com" "0911111111" "HocVien" 1 None (Some 1)
            addUser "hv_binh" "Trần Thị Bình" "binh.tt@gmail.com" "0922222222" "HocVien" 1 None (Some 2)
            addUser "hv_cuong" "Lê Quốc Cường" "cuong.lq@gmail.com" "0933333333" "HocVien" 1 None (Some 3)
            addUser "hv_locked" "Tài khoản Bị Khóa (Demo RB02)" "locked@gmail.com" "0999999999" "HocVien" 0 None (Some 5)

            execNonQuery conn """
INSERT INTO Courses (Code, Name, Level, TuitionFee, TotalSessions, Description, IsActive) VALUES
('IELTS65', 'IELTS Intensive 6.5+', 'Nâng cao', 6500000, 30, 'Luyện thi 4 kỹ năng IELTS mục tiêu 6.5+', 1),
('TOEIC650', 'TOEIC 650+ Cấp tốc', 'Trung cấp', 4200000, 24, 'Luyện đề Nghe - Đọc TOEIC Format mới', 1),
('COMM01', 'Giao tiếp Phản xạ Cơ bản', 'Cơ bản', 3500000, 20, 'Phát âm chuẩn và phản xạ giao tiếp hằng ngày', 1),
('KIDS01', 'Tiếng Anh Thiếu nhi Starters', 'Cơ bản', 3000000, 24, 'Tiếng Anh tương tác cho học sinh tiểu học', 1);

INSERT INTO Rooms (Name, Capacity, Location, IsActive) VALUES
('P.101', 15, 'Tầng 1 - Khu A', 1),
('P.102', 20, 'Tầng 1 - Khu A', 1),
('P.201', 12, 'Tầng 2 - Khu B', 1),
('P.202 (Lab)', 2, 'Tầng 2 - Khu B (Phòng nhỏ test sĩ số)', 1);

INSERT INTO Shifts (Name, DaysOfWeek, TimeRange, IsActive) VALUES
('Ca Sáng 2-4-6', 'T2-T4-T6', '08:00 - 09:30', 1),
('Ca Tối 2-4-6', 'T2-T4-T6', '18:00 - 19:30', 1),
('Ca Tối 3-5-7', 'T3-T5-T7', '18:00 - 19:30', 1),
('Ca Cuối tuần', 'T7-CN', '09:00 - 11:00', 1);

INSERT INTO Classes (Code, Name, CourseId, TeacherId, RoomId, ShiftId, StartDate, EndDate, MaxStudents, Status) VALUES
('IELTS-K01', 'IELTS 6.5+ Khóa 01', 1, 1, 1, 2, '2026-10-01', '2026-12-30', 15, 'Đang học'),
('IELTS-K02', 'IELTS 6.5+ Khóa 02', 1, 2, 2, 3, '2026-12-15', '2027-03-15', 15, 'Đang tuyển sinh'),
('TOEIC-K05', 'TOEIC 650+ Tối 246', 2, 2, 4, 2, '2026-11-01', '2027-01-20', 2, 'Đang tuyển sinh'),
('COMM-K00', 'Giao tiếp K00 (Đã xong)', 3, 1, 3, 1, '2026-07-01', '2026-09-15', 12, 'Đã kết thúc');

INSERT INTO Enrollments (StudentId, ClassId, EnrolledAt, Status, OriginalFee, DiscountAmount, FinalFee, PaidAmount, MidtermScore, FinalExamScore, ListeningScore, SpeakingScore, ReadingScore, WritingScore, FinalScore, IsPassed, TeacherComment) VALUES
(1, 1, '2026-09-25', 'Đang học', 6500000, 500000, 6000000, 4000000, 7.5, 8.0, 7.5, 7.0, 8.0, 7.5, 7.80, 1, 'Học viên chuyên cần tốt, kỹ năng Reading nổi bật.'),
(2, 1, '2026-09-26', 'Đang học', 6500000, 0, 6500000, 6500000, 6.5, 7.0, 6.5, 6.0, 7.0, 6.5, 6.80, 1, 'Có tiến bộ rõ rệt qua từng buổi.'),
(3, 3, '2026-10-28', 'Đang học', 4200000, 200000, 4000000, 2000000, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, ''),
(4, 3, '2026-10-29', 'Đang học', 4200000, 0, 4200000, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, ''),
(1, 4, '2026-06-25', 'Đang học', 3500000, 0, 3500000, 3500000, 8.0, 8.5, 8.5, 8.0, 8.0, 8.0, 8.30, 1, 'Hoàn thành xuất sắc khóa học.');

INSERT INTO PaymentReceipts (ReceiptCode, EnrollmentId, Amount, PaymentMethod, PaymentDate, CreatedBy, Note, IsCancelled, CancelReason) VALUES
('PT-20260925-001', 1, 4000000, 'Chuyển khoản', '2026-09-25 14:20:00', 'quanly', 'Đóng học phí đợt 1 IELTS-K01', 0, ''),
('PT-20260926-002', 2, 6500000, 'Tiền mặt', '2026-09-26 09:15:00', 'quanly', 'Đóng đủ học phí IELTS-K01', 0, ''),
('PT-20261028-003', 3, 2000000, 'Chuyển khoản', '2026-10-28 16:00:00', 'quanly', 'Đóng trước 50% TOEIC-K05', 0, ''),
('PT-20260625-004', 5, 3500000, 'Tiền mặt', '2026-06-25 10:00:00', 'quanly', 'Đóng đủ Giao tiếp K00', 0, '');

INSERT INTO Attendances (EnrollmentId, ClassId, SessionDate, SessionNumber, Status, Note) VALUES
(1, 1, '2026-10-02', 1, 'Có mặt', ''),
(2, 1, '2026-10-02', 1, 'Có mặt', ''),
(1, 1, '2026-10-04', 2, 'Có mặt', ''),
(2, 1, '2026-10-04', 2, 'Đi trễ', 'Trễ 10 phút'),
(1, 1, '2026-10-06', 3, 'Vắng có phép', 'Xin phép bận việc gia đình'),
(2, 1, '2026-10-06', 3, 'Có mặt', '');

INSERT INTO TransferRequests (StudentId, FromEnrollmentId, RequestType, TargetClassId, Reason, Status, CreatedAt, ProcessedBy, ProcessedNote) VALUES
(1, 1, 'Chuyển lớp', 2, 'Xin chuyển sang lớp IELTS-K02 ca tối 3-5-7 do trùng lịch học trên trường.', 'Chờ duyệt', '2026-12-05 10:30:00', '', '');

INSERT INTO AuditLogs (Username, UserRole, Action, EntityType, EntityId, Details, CreatedAt) VALUES
('admin', 'Admin', 'KHỞI TẠO HỆ THỐNG', 'System', '1', 'Khởi tạo cơ sở dữ liệu SQLite và dữ liệu mẫu ban đầu.', '2026-12-01 08:00:00'),
('quanly', 'QuanLy', 'LẬP PHIẾU THU', 'PaymentReceipt', 'PT-20260925-001', 'Thu 4,000,000đ của học viên Nguyễn Văn An (IELTS-K01).', '2026-09-25 14:20:00');
"""

    let private ensureMigrationsAndSessions (conn: SqliteConnection) =
        // Safe migration for existing DBs
        let mutable hasUnlockCol = false
        use pragma = conn.CreateCommand()
        pragma.CommandText <- "PRAGMA table_info(Classes);"
        use r = pragma.ExecuteReader()
        while r.Read() do
            if r.GetString(1) = "IsUnlockedForEdit" then hasUnlockCol <- true
        r.Close()
        if not hasUnlockCol then
            execNonQuery conn "ALTER TABLE Classes ADD COLUMN IsUnlockedForEdit INTEGER NOT NULL DEFAULT 0;"
            execNonQuery conn "ALTER TABLE Classes ADD COLUMN UnlockReason TEXT NOT NULL DEFAULT '';"

        let mutable hasLogoCol = false
        use pragmaCfg = conn.CreateCommand()
        pragmaCfg.CommandText <- "PRAGMA table_info(SystemConfig);"
        use rc = pragmaCfg.ExecuteReader()
        while rc.Read() do
            if rc.GetString(1) = "LogoPath" then hasLogoCol <- true
        rc.Close()
        if not hasLogoCol then
            execNonQuery conn "ALTER TABLE SystemConfig ADD COLUMN LogoPath TEXT NOT NULL DEFAULT '';"

        // Backfill ClassSessions if empty
        if execScalarInt conn "SELECT COUNT(*) FROM ClassSessions" = 0 then
            let classRows =
                use cCmd = conn.CreateCommand()
                cCmd.CommandText <- """
                    SELECT c.Id, c.StartDate, sh.DaysOfWeek, co.TotalSessions, c.Status
                    FROM Classes c
                    JOIN Shifts sh ON c.ShiftId = sh.Id
                    JOIN Courses co ON c.CourseId = co.Id;
                """
                use cr = cCmd.ExecuteReader()
                [ while cr.Read() do
                    yield (cr.GetInt32(0), cr.GetString(1), cr.GetString(2), cr.GetInt32(3), cr.GetString(4) = "Đã kết thúc") ]
            for (cid, sd, days, tot, isDone) in classRows do
                generateSessionsForClass conn None cid sd days tot isDone

    let initialize () =
        use conn = getConnection()
        createSchema conn
        seedDemoData conn
        ensureMigrationsAndSessions conn

    let backupDatabase (destPath: string) : Result<string, string> =
        try
            SqliteConnection.ClearAllPools()
            File.Copy(dbPath, destPath, true)
            Ok (sprintf "Sao lưu CSDL thành công tới: %s" destPath)
        with ex ->
            Error (sprintf "Lỗi sao lưu CSDL: %s" ex.Message)

    let restoreDatabase (srcPath: string) : Result<string, string> =
        try
            if not (File.Exists srcPath) then
                Error "File sao lưu không tồn tại."
            else
                SqliteConnection.ClearAllPools()
                File.Copy(srcPath, dbPath, true)
                use conn = getConnection()
                let _ = execScalarInt conn "SELECT COUNT(*) FROM Users"
                Ok "Phục hồi CSDL thành công! Dữ liệu đã được cập nhật."
        with ex ->
            Error (sprintf "Lỗi phục hồi CSDL (file không hợp lệ): %s" ex.Message)
