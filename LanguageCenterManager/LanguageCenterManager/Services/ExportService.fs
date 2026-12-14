namespace LanguageCenterManager.Services

open System
open System.IO
open System.Xml.Linq
open ClosedXML.Excel
open QuestPDF.Fluent
open QuestPDF.Helpers
open QuestPDF.Infrastructure
open LanguageCenterManager.Data
open LanguageCenterManager.Models

module ExportService =

    let private ensureLicense () =
        QuestPDF.Settings.License <- LicenseType.Community

    let exportReceiptToPdf (receipt: PaymentReceipt) (config: SystemConfig) (outputPath: string) : Result<string, string> =
        try
            ensureLicense()
            let doc =
                Document.Create(fun container ->
                    container.Page(fun page ->
                        page.Size(PageSizes.A5.Landscape())
                        page.Margin(24f)
                        page.DefaultTextStyle(fun x -> x.FontSize(11f))

                        page.Header().Column(fun col ->
                            col.Item().Row(fun row ->
                                if not (String.IsNullOrWhiteSpace config.LogoPath) && File.Exists config.LogoPath then
                                    row.ConstantItem(52f).PaddingRight(10f).Image(config.LogoPath) |> ignore
                                row.RelativeItem().Column(fun c ->
                                    c.Item().Text(config.CenterName).Bold().FontSize(15f).FontColor(Colors.Blue.Darken2) |> ignore
                                    c.Item().Text(sprintf "Địa chỉ: %s  |  ĐT: %s" config.Address config.Phone).FontSize(9f).FontColor(Colors.Grey.Darken1) |> ignore
                                )
                            )
                            col.Item().PaddingTop(8f).AlignCenter().Text("BIÊN LAI THU HỌC PHÍ").Bold().FontSize(16f) |> ignore
                            col.Item().AlignCenter().Text(sprintf "Mã phiếu: %s  -  Ngày: %s" receipt.ReceiptCode receipt.PaymentDate).FontSize(10f) |> ignore
                        )

                        page.Content().PaddingVertical(12f).Column(fun col ->
                            col.Spacing(6f)
                            col.Item().Text(sprintf "Học viên: %s (%s)" receipt.StudentName receipt.StudentCode) |> ignore
                            col.Item().Text(sprintf "Lớp học: %s" receipt.ClassName) |> ignore
                            col.Item().Text(sprintf "Hình thức thanh toán: %s" receipt.PaymentMethod) |> ignore
                            col.Item().Text(sprintf "Số tiền đã thu: %s VNĐ" (receipt.Amount.ToString("N0"))).Bold().FontSize(13f).FontColor(Colors.Green.Darken2) |> ignore
                            if not (String.IsNullOrWhiteSpace receipt.Note) then
                                col.Item().Text(sprintf "Ghi chú: %s" receipt.Note) |> ignore
                            if receipt.IsCancelled then
                                col.Item().Text(sprintf "TRẠNG THÁI: ĐÃ HỦY (%s)" receipt.CancelReason).Bold().FontColor(Colors.Red.Medium) |> ignore
                        )

                        page.Footer().Row(fun row ->
                            row.RelativeItem().Text(sprintf "Người lập phiếu: %s" receipt.CreatedBy).FontSize(9f) |> ignore
                            row.RelativeItem().AlignRight().Text(sprintf "In lúc: %s" (DateTime.Now.ToString("dd/MM/yyyy HH:mm"))).FontSize(9f) |> ignore
                        )
                    ) |> ignore
                )
            doc.GeneratePdf(outputPath)
            Ok (sprintf "Đã xuất biên lai PDF: %s" outputPath)
        with ex ->
            Error (sprintf "Lỗi xuất PDF: %s" ex.Message)

    let exportReportToExcel (rows: RevenueByCourseRow list) (outputPath: string) : Result<string, string> =
        try
            use wb = new XLWorkbook()
            let ws = wb.Worksheets.Add("BaoCaoDoanhThu")
            ws.Cell(1, 1).Value <- "BÁO CÁO DOANH THU & KẾT QUẢ ĐÀO TẠO THEO KHÓA HỌC"
            ws.Cell(1, 1).Style.Font.Bold <- true
            ws.Cell(1, 1).Style.Font.FontSize <- 14.0

            let headers = [| "Khóa học"; "Số lớp"; "Số HV ghi danh"; "Tổng phải thu (VNĐ)"; "Đã thu (VNĐ)"; "Công nợ (VNĐ)"; "Số HV Đạt"; "Số HV Chưa đạt" |]
            for i in 0 .. headers.Length - 1 do
                let cell = ws.Cell(3, i + 1)
                cell.Value <- headers.[i]
                cell.Style.Font.Bold <- true
                cell.Style.Fill.BackgroundColor <- XLColor.LightSteelBlue

            rows
            |> List.iteri (fun idx r ->
                let rowIdx = idx + 4
                ws.Cell(rowIdx, 1).Value <- r.CourseName
                ws.Cell(rowIdx, 2).Value <- r.ClassCount
                ws.Cell(rowIdx, 3).Value <- r.EnrollmentCount
                ws.Cell(rowIdx, 4).Value <- float r.TotalExpected
                ws.Cell(rowIdx, 5).Value <- float r.TotalCollected
                ws.Cell(rowIdx, 6).Value <- float r.TotalDebt
                ws.Cell(rowIdx, 7).Value <- r.PassCount
                ws.Cell(rowIdx, 8).Value <- r.FailCount
            )

            ws.Columns().AdjustToContents() |> ignore
            wb.SaveAs(outputPath)
            Ok (sprintf "Đã xuất báo cáo Excel: %s" outputPath)
        with ex ->
            Error (sprintf "Lỗi xuất Excel: %s" ex.Message)

    let exportFullDatabaseToXml (outputPath: string) : Result<string, string> =
        try
            use conn = Database.getConnection()
            let tableNames = [
                "SystemConfig"; "Users"; "Courses"; "Rooms"; "Shifts"
                "Teachers"; "Students"; "Classes"; "Enrollments"
                "PaymentReceipts"; "Attendances"; "TransferRequests"; "AuditLogs"
            ]
            let root = XElement(XName.Get "LanguageCenterBackup",
                                XAttribute(XName.Get "ExportedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")))

            for tbl in tableNames do
                let tblElem = XElement(XName.Get tbl)
                use cmd = conn.CreateCommand()
                cmd.CommandText <- sprintf "SELECT * FROM %s;" tbl
                use r = cmd.ExecuteReader()
                while r.Read() do
                    let rowElem = XElement(XName.Get "Row")
                    for i in 0 .. r.FieldCount - 1 do
                        let colName = r.GetName(i)
                        let valStr = if r.IsDBNull(i) then "" else string (r.GetValue(i))
                        rowElem.Add(XElement(XName.Get colName, valStr))
                    tblElem.Add(rowElem)
                root.Add(tblElem)

            let doc = XDocument(XDeclaration("1.0", "utf-8", "yes"), [| box root |])
            doc.Save(outputPath)
            Ok (sprintf "Đã xuất dữ liệu XML thành công: %s" outputPath)
        with ex ->
            Error (sprintf "Lỗi xuất XML: %s" ex.Message)

    let exportFullDatabaseToPdf (config: SystemConfig) (courses: Course list) (classes: ClassInfo list) (enrollments: Enrollment list) (logs: AuditLogEntry list) (outputPath: string) : Result<string, string> =
        try
            ensureLicense()
            let doc =
                Document.Create(fun container ->
                    container.Page(fun page ->
                        page.Size(PageSizes.A4)
                        page.Margin(24f)
                        page.DefaultTextStyle(fun x -> x.FontSize(10f))

                        page.Header().Column(fun col ->
                            col.Item().Row(fun row ->
                                if not (String.IsNullOrWhiteSpace config.LogoPath) && File.Exists config.LogoPath then
                                    row.ConstantItem(48f).PaddingRight(10f).Image(config.LogoPath) |> ignore
                                row.RelativeItem().Column(fun c ->
                                    c.Item().Text(config.CenterName).Bold().FontSize(15f).FontColor(Colors.Blue.Darken2) |> ignore
                                    c.Item().Text(sprintf "Địa chỉ: %s  |  ĐT: %s" config.Address config.Phone).FontSize(9f).FontColor(Colors.Grey.Darken1) |> ignore
                                )
                            )
                            col.Item().PaddingTop(6f).Text("BÁO CÁO SAO LƯU DỮ LIỆU HỆ THỐNG").Bold().FontSize(14f) |> ignore
                            col.Item().Text(sprintf "Ngày xuất: %s" (DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"))).FontSize(9f).FontColor(Colors.Grey.Darken1) |> ignore
                        )

                        page.Content().PaddingVertical(10f).Column(fun col ->
                            col.Spacing(8f)
                            col.Item().Text(sprintf "1. Tổng quan: %d Khóa học | %d Lớp học | %d Hồ sơ ghi danh" courses.Length classes.Length enrollments.Length).Bold() |> ignore

                            col.Item().PaddingTop(4f).Text("2. Danh sách Lớp học:").Bold() |> ignore
                            for c in classes do
                                col.Item().Text(sprintf "  • %s - %s | GV: %s | Phòng: %s | Sĩ số: %d/%d | %s" c.Code c.Name c.TeacherName c.RoomName c.CurrentStudents c.MaxStudents c.Status).FontSize(9f) |> ignore

                            col.Item().PaddingTop(4f).Text("3. Tình hình Học phí & Kết quả:").Bold() |> ignore
                            for e in enrollments do
                                col.Item().Text(sprintf "  • %s (%s) - Lớp %s | Phải đóng: %sđ | Đã đóng: %sđ | Còn nợ: %sđ | KQ: %s"
                                    e.StudentName e.StudentCode e.ClassCode (e.FinalFee.ToString("N0")) (e.PaidAmount.ToString("N0")) (e.RemainingDebt.ToString("N0")) e.ResultDisplay).FontSize(9f) |> ignore

                            col.Item().PaddingTop(4f).Text("4. Nhật ký Hệ thống gần nhất (Top 15):").Bold() |> ignore
                            for l in logs |> List.truncate 15 do
                                col.Item().Text(sprintf "  • [%s] %s (%s): %s - %s" l.CreatedAt l.Username l.UserRole l.Action l.Details).FontSize(8.5f) |> ignore
                        )

                        page.Footer().AlignRight().Text(fun x ->
                            x.Span("Trang ") |> ignore
                            x.CurrentPageNumber() |> ignore
                            x.Span(" / ") |> ignore
                            x.TotalPages() |> ignore
                        )
                    ) |> ignore
                )
            doc.GeneratePdf(outputPath)
            Ok (sprintf "Đã xuất dữ liệu PDF thành công: %s" outputPath)
        with ex ->
            Error (sprintf "Lỗi xuất PDF: %s" ex.Message)
