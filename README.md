# Phần mềm Quản lý Hoạt động Đào tạo tại Trung tâm Ngoại ngữ (`LanguageCenterManager`)

Ứng dụng desktop đa nền tảng xây dựng bằng **F# + Avalonia UI (.NET 10)** theo mô hình **MVVM**, sử dụng **SQLite (`Microsoft.Data.Sqlite`)** nhúng sẵn trong project. Hệ thống quản lý khép kín toàn bộ hoạt động đào tạo của trung tâm ngoại ngữ với **4 vai trò phân quyền**, **7 luồng nghiệp vụ cốt lõi**, **17 ràng buộc nghiệp vụ tự động (RB01–RB17)** và bộ kiểm thử tự động **xUnit**.

---

## Mục lục
1. [Công nghệ & Thư viện sử dụng](#1-công-nghệ--thư-viện-sử-dụng)
2. [Kiến trúc & Cấu trúc thư mục](#2-kiến-trúc--cấu-trúc-thư-mục)
3. [Cơ sở dữ liệu SQLite (15 bảng)](#3-cơ-sở-dữ-liệu-sqlite-15-bảng)
4. [Tài khoản Demo mặc định](#4-tài-khoản-demo-mặc-định)
5. [Chi tiết Chức năng theo Vai trò](#5-chi-tiết-chức-năng-theo-vai-trò)
6. [Các Luồng Nghiệp vụ Chính](#6-các-luồng-nghiệp-vụ-chính)
7. [Bảng Ràng buộc Nghiệp vụ (RB01–RB17)](#7-bảng-ràng-buộc-nghiệp-vụ-rb01rb17)
8. [Hướng dẫn Chạy, Kiểm thử & Đóng gói](#8-hướng-dẫn-chạy-kiểm-thử--đóng-gói)

---

## 1. Công nghệ & Thư viện sử dụng

| Thành phần | Công nghệ / Package | Phiên bản |
|---|---|---|
| Nền tảng & Ngôn ngữ | .NET (`net10.0`) / F# | .NET 10.0 |
| Giao diện Desktop | `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent2`, `Avalonia.Fonts.Inter` | `12.2.1` |
| Bảng dữ liệu | `Avalonia.Controls.DataGrid` | `12.1.2` |
| MVVM | `CommunityToolkit.Mvvm` | `8.4.2` |
| Cơ sở dữ liệu | `Microsoft.Data.Sqlite` (WAL mode + Foreign Keys ON) | `11.0.0` |
| Bảo mật mật khẩu | PBKDF2-SHA256 (`Rfc2898DeriveBytes.Pbkdf2`, 100.000 vòng lặp, salt 16-byte ngẫu nhiên) | Built-in .NET |
| Xuất PDF | `QuestPDF` (Community License — Biên lai & Báo cáo có Logo) | `2026.9.2` |
| Xuất Excel | `ClosedXML` | `0.105.1` |
| Biểu đồ thống kê | `LiveChartsCore.SkiaSharpView.Avalonia` | `2.2.0` |
| Kiểm thử tự động | `xUnit` (`LanguageCenterManager.Tests`) | .NET 10 |

---

## 2. Kiến trúc & Cấu trúc thư mục

Project áp dụng kiến trúc phân lớp rõ ràng kết hợp mô hình **MVVM** (`ViewLocator` tự động ánh xạ `*ViewModel` sang `*View`):

```text
6551071056_NguyenNgocNga_LanguageCenterManager/
├── README.md
└── LanguageCenterManager/
    ├── LanguageCenterManager.slnx                 # Solution tổng hợp App + Tests
    ├── LanguageCenterManager/                     # Ứng dụng chính (Avalonia WinExe)
    │   ├── Models/
    │   │   └── Domain.fs                          # Thực thể, hằng số Roles/Status, computed properties
    │   ├── Data/
    │   │   └── Database.fs                        # Khởi tạo SQLite, PBKDF2, seed dữ liệu, sinh ClassSessions, Backup/Restore
    │   ├── Services/
    │   │   ├── BusinessService.fs                 # Toàn bộ luồng nghiệp vụ & kiểm tra ràng buộc RB01–RB17
    │   │   ├── ExportService.fs                   # Xuất PDF (QuestPDF), Excel (ClosedXML), XML (System.Xml.Linq)
    │   │   └── FilePickerService.fs               # Hộp thoại Save/Open chuẩn OS (StorageProvider) & mở file sau xuất
    │   ├── ViewModels/
    │   │   ├── ViewModelBase.fs                   # Base ObservableObject, NavItem, ActionCommand
    │   │   ├── MainViewModel.fs                   # Điều hướng Sidebar theo Role, quản lý phiên đăng nhập
    │   │   ├── LoginViewModel.fs                  # Đăng nhập & gửi yêu cầu Quên mật khẩu
    │   │   ├── ProfileViewModel.fs                # Cập nhật thông tin cá nhân & đổi mật khẩu
    │   │   ├── AdminViewModel.fs                  # Quản lý tài khoản, duyệt quên MK, Audit Log, Cấu hình, Xuất/Sao lưu
    │   │   ├── ManagerViewModel.fs                # Dashboard, Lớp học, Ghi danh & Học phí, GV/HV & Lương, Danh mục, Duyệt chuyển lớp
    │   │   ├── TeacherViewModel.fs                # Điểm danh theo buổi, Nhập điểm & xét Đạt/Rớt, Lịch dạy chi tiết
    │   │   └── StudentViewModel.fs                # Xem điểm, chuyên cần, TKB buổi học, công nợ & gửi yêu cầu
    │   ├── Views/
    │   │   ├── MainWindow.axaml(.fs)              # Khung giao diện chính với Sidebar bên trái
    │   │   ├── LoginView.axaml(.fs)               # Màn hình Đăng nhập & Quên mật khẩu
    │   │   ├── ProfileView.axaml(.fs)             # Màn hình Tài khoản cá nhân
    │   │   ├── AdminView.axaml(.fs)               # Giao diện Admin
    │   │   ├── ManagerView.axaml(.fs)             # Giao diện Quản lý / Giáo vụ
    │   │   ├── TeacherView.axaml(.fs)             # Giao diện Giảng viên
    │   │   └── StudentView.axaml(.fs)             # Giao diện Học viên
    │   ├── App.axaml(.fs)                         # Styles toàn cục (Card, KPI Card, DataGrid, Sidebar)
    │   ├── ViewLocator.fs                         # Ánh xạ ViewModel -> View
    │   └── Program.fs                             # Entry point
    └── LanguageCenterManager.Tests/               # Project kiểm thử tự động xUnit
        └── Tests.fs                               # 5 bộ test kiểm tra RB01–RB17 & các luồng nghiệp vụ
```

---

## 3. Cơ sở dữ liệu SQLite (15 bảng)

Khi khởi động lần đầu, `Database.initialize()` tự động tạo file `language_center.db` (tại thư mục chạy ứng dụng, hoặc `%LocalAppData%\LanguageCenterManager` nếu chạy từ `Program Files`) với **15 bảng** và dữ liệu mẫu sẵn sàng demo:

1. `SystemConfig`: Thông tin trung tâm (tên, địa chỉ, SĐT, `LogoPath`) và quy định chung (`DefaultMaxStudents`, `PassingScore`, `MaxAbsentPercent`).
2. `Users`: Tài khoản đăng nhập, mật khẩu băm PBKDF2, vai trò (`Admin`, `QuanLy`, `GiangVien`, `HocVien`), trạng thái khóa `IsActive`, liên kết `LinkedTeacherId` / `LinkedStudentId`.
3. `PasswordResetRequests`: Hàng đợi yêu cầu cấp lại mật khẩu từ màn hình Quên mật khẩu.
4. `Courses`: Danh mục khóa học (`IELTS65`, `TOEIC650`, `COMM01`, `KIDS01`), học phí, số buổi, trạng thái.
5. `Rooms`: Phòng học và sức chứa (`P.101`, `P.102`, `P.201`, `P.202 (Lab)`).
6. `Shifts`: Ca học theo thứ và khung giờ (`T2-T4-T6`, `T3-T5-T7`, `T7-CN`).
7. `Teachers`: Hồ sơ giảng viên (mã, trình độ, chứng chỉ, `HourlyRate`).
8. `Students`: Hồ sơ học viên (mã, ngày sinh, điểm thi đầu vào `EntryScore`).
9. `Classes`: Lớp học gắn Khóa học, Giảng viên, Phòng học, Ca học, ngày khai giảng/kết thúc, sĩ số tối đa, trạng thái (`Đang tuyển sinh`, `Đang học`, `Đã kết thúc`) và cờ mở khóa ngoại lệ (`IsUnlockedForEdit`, `UnlockReason`).
10. `ClassSessions`: Lịch từng buổi học (`SessionNumber`, `SessionDate`, `DayOfWeekLabel`, `Status`) tự động sinh khi mở/sửa lớp.
11. `Enrollments`: Hồ sơ ghi danh học viên vào lớp, công nợ (`OriginalFee`, `DiscountAmount`, `FinalFee`, `PaidAmount`), điểm số (`MidtermScore`, `FinalExamScore`, 4 kỹ năng `Listening/Speaking/Reading/Writing`, `FinalScore`, `IsPassed`, `TeacherComment`).
12. `PaymentReceipts`: Phiếu thu học phí (mã phiếu, số tiền, hình thức, người lập, trạng thái hủy `IsCancelled`, `CancelReason`).
13. `Attendances`: Điểm danh từng buổi (`Có mặt`, `Vắng có phép`, `Vắng không phép`, `Đi trễ`, ghi chú).
14. `TransferRequests`: Yêu cầu chuyển lớp / bảo lưu của học viên.
15. `AuditLogs`: Nhật ký hệ thống ghi lại mọi thao tác quan trọng (đăng nhập, tạo/khóa TK, mở lớp, lập/hủy phiếu thu, nhập điểm, mở khóa RB15, xuất dữ liệu...).

---

## 4. Tài khoản Demo mặc định

Tất cả tài khoản mẫu sử dụng mật khẩu mặc định **`123456`**:

| Tên đăng nhập | Vai trò | Mục đích kiểm thử |
|---|---|---|
| `admin` | Quản trị viên (Admin) | Quản trị tài khoản, duyệt quên MK, Audit Log, cấu hình & xuất XML/PDF/DB |
| `quanly` | Quản lý / Giáo vụ | Vận hành toàn bộ danh mục, lớp học, ghi danh, học phí, lương GV, báo cáo |
| `gv_lan` | Giảng viên (Cô Nguyễn Thị Lan) | Xem lớp phụ trách (`IELTS-K01`, `COMM-K00`), điểm danh, chấm điểm |
| `gv_minh` | Giảng viên (Thầy Trần Quang Minh) | Xem lớp phụ trách (`IELTS-K02`, `TOEIC-K05`) |
| `hv_an` | Học viên (Nguyễn Văn An) | Tra cứu TKB, bảng điểm, chuyên cần, công nợ, gửi yêu cầu chuyển lớp |
| `hv_binh` | Học viên (Trần Thị Bình) | Tra cứu thông tin cá nhân lớp `IELTS-K01` |
| `hv_cuong` | Học viên (Lê Quốc Cường) | Học viên lớp `TOEIC-K05` (còn công nợ) |
| `hv_locked` | Học viên (Đã khóa) | Test trực tiếp ràng buộc **RB02** (tài khoản bị khóa không thể đăng nhập) |

---

## 5. Chi tiết Chức năng theo Vai trò

### 0. Chức năng chung (Tất cả vai trò)
- **Xác thực:** Đăng nhập tự động điều hướng Sidebar & giao diện theo vai trò; Đăng xuất có ghi Audit Log.
- **Quên mật khẩu:** Gửi yêu cầu cấp lại mật khẩu ngay trên màn hình Đăng nhập để Admin phê duyệt.
- **Tài khoản cá nhân:** Xem/cập nhật họ tên, email, SĐT và đổi mật khẩu (xác thực mật khẩu cũ bằng PBKDF2).

### 1. Admin (Quản trị hệ thống)
- **Tài khoản & Phân quyền:** Tìm kiếm, tạo tài khoản mới (kiểm tra trùng Username **RB01**), khóa/mở khóa (**RB02**), reset mật khẩu về `123456`, duyệt/từ chối yêu cầu Quên mật khẩu.
- **Nhật ký hệ thống (Audit Log):** Giao diện 3 phần (Thanh lọc -> Bảng log -> Khung chi tiết đầy đủ nội dung dòng đang chọn).
- **Cấu hình & Xuất/Sao lưu:** Thiết lập tên trung tâm, địa chỉ, SĐT, chọn file ảnh **Logo trung tâm**, cấu hình sĩ số mặc định, điểm đạt chuẩn & tỷ lệ vắng tối đa (**RB16**); xuất toàn bộ dữ liệu ra `.XML`, báo cáo `.PDF` (kèm Logo, tự động mở xem), sao lưu & phục hồi `.DB` qua hộp thoại hệ điều hành.

### 2. Quản lý / Giáo vụ (Vận hành cốt lõi)
- **Tổng quan & Báo cáo:** 5 thẻ KPI (Học viên đang học, Lớp hoạt động, Đã thực thu, Công nợ, Yêu cầu chờ duyệt), bộ lọc **Từ ngày – Đến ngày**, biểu đồ cột Doanh thu/Công nợ (`CartesianChart`), biểu đồ tròn tỷ lệ Đạt/Chưa đạt (`PieChart`), bảng thống kê xuất Excel (`.xlsx`).
- **Lớp học & Xếp lịch:** Mở lớp mới hoặc cập nhật lớp học với kiểm tra trùng lịch giảng viên (**RB05**), trùng phòng (**RB06**), ngày kết thúc (**RB04**), sức chứa phòng (**RB07**); tự động sinh lịch buổi học; đổi trạng thái lớp; **Mở khóa lớp đã kết thúc (RB15)** kèm lý do bắt buộc.
- **Ghi danh & Học phí (2-trong-1):** Ghi danh học viên vào lớp (kiểm tra sĩ số **RB08**, trùng lớp **RB09**, trùng lịch **RB10**, giảm giá **RB12**); chọn dòng công nợ tự điền số tiền thu (**RB11**); xuất biên lai PDF (có Logo); hủy phiếu thu có lý do & ghi Audit Log (**RB13**).
- **Hồ sơ GV & HV:** Thêm (tự động tạo tài khoản đăng nhập), cập nhật (đồng bộ sang bảng `Users`), xóa mềm (**RB17**), xem chi tiết và **Bảng lương Giảng viên** tự tính theo số buổi đã giảng dạy thực tế (`1.5 giờ/buổi × HourlyRate`).
- **Danh mục Đào tạo:** Thêm, sửa, xóa mềm Khóa học, Phòng học, Ca học.
- **Chuyển lớp / Bảo lưu:** Duyệt hoặc từ chối yêu cầu từ học viên; khi chuyển lớp tự động cập nhật trạng thái lớp cũ và tạo ghi danh lớp mới **giữ nguyên số tiền đã đóng**.

### 3. Giảng viên
- Chỉ xem các lớp mình phụ trách (**RB03**).
- **Lớp dạy & Điểm danh:** Chọn nhanh buổi học từ danh sách buổi đã sinh tự động, chấm công chuyên cần (`Có mặt`, `Vắng có phép`, `Vắng không phép`, `Đi trễ`) + ghi chú. Tự động khóa khi lớp `Đã kết thúc` (**RB15**), hiển thị cảnh báo vàng nếu được Quản lý mở khóa tạm thời.
- **Bảng điểm & Đánh giá:** Nhập điểm Giữa kỳ (40%), Cuối kỳ (60%) hoặc 4 kỹ năng Nghe – Nói – Đọc – Viết (thang 0–10, **RB14**) + nhận xét; tự động tính điểm tổng kết và xét **Đạt / Chưa đạt** (**RB16**).
- **Lịch dạy theo Buổi:** Xem thời khóa biểu chi tiết từng buổi của các lớp đang dạy.

### 4. Học viên
- Chỉ xem dữ liệu của bản thân (**RB03**).
- **Kết quả Học tập & Điểm danh:** Tra cứu danh sách lớp đang học, điểm tổng kết, kết quả Đạt/Chưa đạt, nhận xét GV và lịch sử điểm danh từng buổi.
- **Thời khóa biểu Buổi học:** Xem chi tiết ngày học, thứ, khung giờ, phòng học, giảng viên.
- **Học phí & Đăng ký:** Xem công nợ từng lớp, lịch sử phiếu thu, đăng ký lớp đang mở (**RB08–RB10**) và gửi yêu cầu Chuyển lớp / Bảo lưu.

---

## 6. Các Luồng Nghiệp vụ Chính

1. **Xác thực & Phân quyền:** Nhập Username/Password -> Kiểm tra PBKDF2 & `IsActive` (**RB02**) -> Ghi Audit Log -> Tự động mở Sidebar & màn hình theo `Role`.
2. **Mở lớp & Xếp lịch:** Chọn Khóa, GV, Phòng, Ca, Ngày -> Kiểm tra **RB04–RB07** -> Lưu lớp + tự động sinh `ClassSessions`.
3. **Ghi danh & Thu học phí:** Chọn HV & Lớp -> Kiểm tra **RB08–RB10, RB12** -> Tạo công nợ -> Lập phiếu thu (**RB11**) -> Xuất biên lai PDF.
4. **Điểm danh & Giảng dạy:** GV chọn lớp & buổi học -> Chấm chuyên cần -> Cập nhật số buổi vắng của học viên theo thời gian thực.
5. **Nhập điểm & Xét Đạt/Rớt:** GV nhập điểm (**RB14–RB15**) -> Hệ thống tính `FinalScore` và xét Đạt/Chưa đạt (**RB16**) -> HV tra cứu ngay trên cổng Học viên.
6. **Chuyển lớp / Bảo lưu:** HV gửi yêu cầu -> Giáo vụ duyệt -> Chuyển trạng thái lớp cũ (`Đã chuyển lớp` / `Bảo lưu`), giữ nguyên `PaidAmount` sang lớp mới.
7. **Quản trị & Báo cáo:** Giáo vụ lọc báo cáo theo ngày, xem biểu đồ cột/tròn & xuất Excel; Admin xem Audit Log, duyệt Quên MK, xuất XML/PDF và Backup/Restore SQLite.

---

## 7. Bảng Ràng buộc Nghiệp vụ (RB01–RB17)

| Nhóm | Mã RB | Nội dung ràng buộc chi tiết | Xử lý trong hệ thống |
|---|---|---|---|
| Tài khoản & Bảo mật | **RB01** | Tên đăng nhập (`Username`) duy nhất trong toàn hệ thống. | Chặn tạo mới, báo lỗi `[RB01]`. |
| | **RB02** | Tài khoản bị khóa (`IsActive = false`) không thể đăng nhập. | Chặn đăng nhập, báo lỗi `[RB02]`. |
| | **RB03** | Mỗi vai trò chỉ thao tác trên dữ liệu của mình. | Lọc truy vấn SQL theo `TeacherId` / `StudentId`. |
| Lớp học & Lịch dạy | **RB04** | Ngày kết thúc lớp học phải lớn hơn Ngày khai giảng. | Chặn lưu/sửa lớp, báo lỗi `[RB04]`. |
| | **RB05** | Chống trùng lịch Giảng viên (cùng Thứ, Ca, khoảng ngày giao nhau). | Chặn mở/sửa lớp, báo tên lớp bị trùng `[RB05]`. |
| | **RB06** | Chống trùng phòng học (cùng Thứ, Ca, khoảng ngày giao nhau). | Chặn mở/sửa lớp, báo tên lớp dùng phòng `[RB06]`. |
| | **RB07** | Sĩ số tối đa của lớp không vượt quá sức chứa phòng học. | Chặn lưu, báo sức chứa tối đa của phòng `[RB07]`. |
| Ghi danh & Học viên | **RB08** | Không cho ghi danh nếu sĩ số hiện tại đã đạt sĩ số tối đa. | Chặn ghi danh, báo `[RB08] Lớp đã đầy`. |
| | **RB09** | Một học viên không thể ghi danh 2 lần vào cùng 1 lớp đang mở. | Kiểm tra cặp `(StudentId, ClassId)` trước khi thêm. |
| | **RB10** | Học viên không thể học 2 lớp khác nhau trùng Thứ và Ca học. | Kiểm tra giao thời gian các lớp HV đang học `[RB10]`. |
| Học phí & Tài chính | **RB11** | Số tiền đóng một lần phải `> 0` và `<=` công nợ còn lại. | Chặn lập phiếu thu, báo `[RB11]`. |
| | **RB12** | Thực thu = Học phí gốc - Giảm giá (`0 <= Giảm giá <= Gốc`). | Kiểm tra và tự tính `FinalFee` trước khi lưu. |
| | **RB13** | Phiếu thu không được xóa cứng, chỉ Hủy có lý do + Audit Log. | Ẩn nút Xóa, bắt buộc nhập lý do khi Hủy `[RB13]`. |
| Điểm danh & Điểm số | **RB14** | Điểm số nằm trong thang quy định (`0.0` đến `10.0`). | Validate mọi cột điểm & điểm đầu vào `[RB14]`. |
| | **RB15** | Khóa điểm danh/sửa điểm lớp `Đã kết thúc` (trừ khi QL mở khóa). | Khóa nhập liệu & chặn lưu `[RB15]`; QL mở khóa phải ghi lý do. |
| | **RB16** | Đạt khóa học khi `FinalScore >= PassingScore` và vắng `<= MaxAbsentPercent`. | Tự động tính `IsPassed` theo cấu hình `SystemConfig`. |
| Toàn vẹn dữ liệu | **RB17** | Xóa mềm Khóa học, Giảng viên, Học viên đã có dữ liệu phát sinh. | Chuyển `IsActive = 0` thay vì `DELETE` để bảo toàn lịch sử. |

---

## 8. Hướng dẫn Chạy, Kiểm thử & Đóng gói

### Yêu cầu môi trường
- **Windows 10/11 (x64)**
- **.NET 10 SDK** (chỉ cần khi build/run từ mã nguồn; bản `publish/` chạy độc lập không cần cài SDK)

### Chạy ứng dụng từ mã nguồn
```powershell
dotnet run --project LanguageCenterManager/LanguageCenterManager/LanguageCenterManager.fsproj
```

### Build toàn bộ Solution
```powershell
dotnet build LanguageCenterManager/LanguageCenterManager.slnx
```

### Chạy bộ Kiểm thử Tự động (`xUnit`)
```powershell
dotnet test LanguageCenterManager/LanguageCenterManager.slnx
```
Bao gồm 5 bộ kiểm thử tự động xác minh: PBKDF2 & RB01–RB02, Quên mật khẩu, RB04–RB07 & sinh 30 buổi học, RB08–RB10 & chuyển lớp bảo toàn học phí, RB11–RB17 & bảng lương giảng viên + lọc báo cáo.

### Đóng gói phát hành chạy độc lập (`win-x64`)
```powershell
dotnet publish LanguageCenterManager/LanguageCenterManager/LanguageCenterManager.fsproj -c Release -r win-x64 --self-contained true -o ./publish
```
Sau khi đóng gói, chạy trực tiếp file `publish/LanguageCenterManager.exe` trên bất kỳ máy Windows x64 nào.
