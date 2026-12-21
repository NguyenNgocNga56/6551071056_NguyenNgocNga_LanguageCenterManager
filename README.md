# Hệ thống Quản lý Hoạt động Đào tạo tại Trung tâm Ngoại ngữ

Ứng dụng desktop xây dựng bằng **F# + Avalonia UI (.NET 10)** kết hợp **SQLite (`Microsoft.Data.Sqlite`)** chạy sẵn trong project, hỗ trợ đầy đủ 4 vai trò (**Admin**, **Quản lý / Giáo vụ**, **Giảng viên**, **Học viên**) cùng 17 ràng buộc nghiệp vụ chặt chẽ (**RB01–RB17**).

## 1. Công nghệ sử dụng
- **Ngôn ngữ & Framework:** F# (.NET 10), Avalonia UI 12 (`Fluent2Theme`, `DataGrid`)
- **Cơ sở dữ liệu:** SQLite (`Microsoft.Data.Sqlite`, chế độ `WAL` + `PRAGMA foreign_keys = ON`), tự động khởi tạo schema và dữ liệu mẫu khi chạy lần đầu
- **Bảo mật:** Băm mật khẩu **PBKDF2-SHA256** (100.000 vòng lặp, salt 16-byte ngẫu nhiên mỗi tài khoản)
- **Xuất báo cáo & Biểu đồ:** `QuestPDF` (Biên lai học phí & Báo cáo tổng hợp kèm Logo trung tâm), `ClosedXML` (Excel `.xlsx`), `System.Xml.Linq` (`.xml`), `LiveChartsCore.SkiaSharpView.Avalonia` (Biểu đồ cột doanh thu & Biểu đồ tròn tỷ lệ Đạt/Chưa đạt)
- **Kiểm thử tự động:** `xUnit` (`LanguageCenterManager.Tests`)

## 2. Tài khoản Demo mặc định (Mật khẩu: `123456`)
| Tên đăng nhập | Vai trò | Mục đích |
|---|---|---|
| `admin` | Quản trị viên (Admin) | Quản lý tài khoản, duyệt quên mật khẩu, Audit Log, cấu hình & sao lưu |
| `quanly` | Quản lý / Giáo vụ | Danh mục, hồ sơ GV/HV, mở lớp & xếp lịch, ghi danh, thu học phí, báo cáo |
| `gv_lan` | Giảng viên | Xem lớp phụ trách, điểm danh, nhập điểm & lịch dạy chi tiết |
| `hv_an` | Học viên | Xem thời khóa biểu, bảng điểm, chuyên cần, công nợ & gửi yêu cầu |
| `hv_locked` | Học viên (Đã khóa) | Kiểm thử ràng buộc **RB02** (tài khoản bị khóa không thể đăng nhập) |

## 3. Phân hệ & Luồng nghiệp vụ chính
1. **Xác thực & Tài khoản cá nhân:** Đăng nhập điều hướng tự động theo quyền, đổi mật khẩu, cập nhật thông tin cá nhân, gửi yêu cầu Quên mật khẩu để Admin duyệt cấp lại.
2. **Admin:** Tạo/khóa/mở khóa/reset mật khẩu tài khoản, duyệt yêu cầu quên mật khẩu, tra cứu Audit Log 3 phần (lọc + bảng + chi tiết), cấu hình thông tin trung tâm + Logo PDF + ngưỡng điểm đạt/tỷ lệ vắng, xuất `.xml`/`.pdf` và sao lưu/phục hồi `.db` qua hộp thoại Windows.
3. **Quản lý / Giáo vụ:**
   - **Tổng quan & Báo cáo:** 5 thẻ KPI, bộ lọc Từ ngày – Đến ngày, biểu đồ cột doanh thu & biểu đồ tròn Đạt/Chưa đạt, xuất Excel.
   - **Lớp học & Xếp lịch:** Mở/sửa lớp kiểm tra trùng lịch giảng viên & phòng học, tự động sinh lịch buổi học chi tiết (`ClassSessions`), mở khóa tạm thời lớp đã kết thúc (**RB15**).
   - **Ghi danh & Học phí (2-trong-1):** Ghi danh vào lớp, tự động tính công nợ, lập phiếu thu, xuất biên lai PDF (có Logo trung tâm), hủy phiếu thu có lý do (**RB13**).
   - **Hồ sơ GV & HV:** Tự tạo tài khoản đăng nhập khi thêm hồ sơ, cập nhật, xóa mềm (**RB17**), tính bảng lương giảng viên theo số buổi đã dạy.
   - **Chuyển lớp / Bảo lưu:** Duyệt yêu cầu của học viên, giữ nguyên lịch sử đóng học phí khi chuyển lớp.
4. **Giảng viên:** Chỉ xem lớp mình phụ trách (**RB03**), chọn nhanh buổi học để điểm danh, nhập điểm giữa kỳ/cuối kỳ/4 kỹ năng tự động xét Đạt/Chưa đạt (**RB16**), xem lịch dạy chi tiết.
5. **Học viên:** Xem thời khóa biểu buổi học, bảng điểm & nhận xét, lịch sử điểm danh, công nợ & phiếu thu, đăng ký lớp mở và gửi yêu cầu chuyển lớp/bảo lưu.

## 4. Ràng buộc nghiệp vụ đã cài đặt (RB01–RB17)
- **RB01:** Tên đăng nhập (`Username`) duy nhất.
- **RB02:** Tài khoản bị khóa (`IsActive = false`) không thể đăng nhập.
- **RB03:** Phân quyền dữ liệu theo `UserID` / `TeacherId` / `StudentId`.
- **RB04:** Ngày kết thúc lớp học phải lớn hơn ngày khai giảng.
- **RB05 & RB06:** Chống trùng lịch Giảng viên và Phòng học theo Thứ + Ca + Khoảng ngày giao nhau.
- **RB07:** Sĩ số tối đa của lớp không vượt quá sức chứa phòng học.
- **RB08, RB09, RB10:** Chặn ghi danh khi lớp đầy, chặn ghi danh trùng lớp, chặn trùng lịch học của học viên.
- **RB11, RB12, RB13:** Số tiền thu `> 0` và `<=` công nợ còn lại; giảm giá `<=` học phí gốc; không xóa phiếu thu (chỉ Hủy có lý do + ghi Audit Log).
- **RB14, RB15, RB16:** Điểm số từ `0.0–10.0`; khóa điểm danh/sửa điểm khi lớp đã kết thúc (trừ khi Quản lý mở khóa có lý do); xét Đạt khi `FinalScore >= PassingScore` và tỷ lệ vắng `<= MaxAbsentPercent`.
- **RB17:** Xóa mềm Khóa học, Giảng viên, Học viên đã có dữ liệu phát sinh.

## 5. Hướng dẫn Chạy, Kiểm thử & Đóng gói
- **Chạy ứng dụng:**
  ```powershell
  dotnet run --project LanguageCenterManager/LanguageCenterManager/LanguageCenterManager.fsproj
  ```
- **Chạy kiểm thử tự động (`xUnit`):**
  ```powershell
  dotnet test LanguageCenterManager/LanguageCenterManager.slnx
  ```
- **Đóng gói chạy độc lập (Windows x64, không cần cài sẵn .NET SDK):**
  ```powershell
  dotnet publish LanguageCenterManager/LanguageCenterManager/LanguageCenterManager.fsproj -c Release -r win-x64 --self-contained true -o ./publish
  ```
