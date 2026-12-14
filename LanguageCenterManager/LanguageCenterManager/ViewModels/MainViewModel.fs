namespace LanguageCenterManager.ViewModels

open System.Collections.ObjectModel
open LanguageCenterManager.Data
open LanguageCenterManager.Models
open LanguageCenterManager.Services

type MainViewModel() as this =
    inherit ViewModelBase()

    do Database.initialize()

    let mutable currentUser: UserAccount option = None
    let mutable roleViewModel: ViewModelBase option = None
    let mutable currentViewModel: ViewModelBase = Unchecked.defaultof<ViewModelBase>
    let mutable isLoggedIn = false
    let mutable headerTitle = "Đăng nhập Hệ thống"
    let mutable userNameDisplay = ""
    let mutable userRoleDisplay = ""

    let navItems = ObservableCollection<NavItem>()
    let mutable selectedNavItem: NavItem = Unchecked.defaultof<NavItem>

    let populateNavItems (role: string) =
        navItems.Clear()
        let items =
            match role with
            | Roles.Admin -> [
                { Key = "users"; Title = "Tài khoản & Phân quyền"; Icon = "👤" }
                { Key = "logs"; Title = "Nhật ký Hệ thống"; Icon = "📋" }
                { Key = "config"; Title = "Cấu hình & Sao lưu"; Icon = "⚙️" }
              ]
            | Roles.Manager -> [
                { Key = "dashboard"; Title = "Tổng quan & Báo cáo"; Icon = "📊" }
                { Key = "classes"; Title = "Lớp học & Xếp lịch"; Icon = "🏫" }
                { Key = "enroll_fee"; Title = "Ghi danh & Học phí"; Icon = "💳" }
                { Key = "people"; Title = "Học viên & Giảng viên"; Icon = "👥" }
                { Key = "catalog"; Title = "Danh mục Đào tạo"; Icon = "📚" }
                { Key = "requests"; Title = "Chuyển lớp / Bảo lưu"; Icon = "🔄" }
              ]
            | Roles.Teacher -> [
                { Key = "attendance"; Title = "Lớp dạy & Điểm danh"; Icon = "✅" }
                { Key = "grading"; Title = "Bảng điểm & Đánh giá"; Icon = "📝" }
                { Key = "schedule"; Title = "Lịch dạy theo Buổi"; Icon = "📆" }
              ]
            | Roles.Student -> [
                { Key = "study"; Title = "Kết quả Học tập"; Icon = "📅" }
                { Key = "schedule"; Title = "Thời khóa biểu Buổi học"; Icon = "📆" }
                { Key = "tuition"; Title = "Học phí & Đăng ký"; Icon = "💰" }
              ]
            | _ -> []
        for it in items do navItems.Add(it)

    let rec showLogin () =
        currentUser <- None
        roleViewModel <- None
        navItems.Clear()
        this.IsLoggedIn <- false
        this.HeaderTitle <- "Đăng nhập Hệ thống"
        this.UserNameDisplay <- ""
        this.UserRoleDisplay <- ""
        this.CurrentViewModel <- (LoginViewModel(onLoginSuccess) :> ViewModelBase)

    and navigateToRoleHome (user: UserAccount) =
        currentUser <- Some user
        this.IsLoggedIn <- true
        this.UserNameDisplay <- user.FullName
        this.UserRoleDisplay <- user.RoleDisplay
        populateNavItems user.Role

        let vm: ViewModelBase =
            match user.Role with
            | Roles.Admin -> AdminViewModel(user) :> ViewModelBase
            | Roles.Manager -> ManagerViewModel(user) :> ViewModelBase
            | Roles.Teacher -> TeacherViewModel(user) :> ViewModelBase
            | Roles.Student -> StudentViewModel(user) :> ViewModelBase
            | _ -> ProfileViewModel(user, fun u -> currentUser <- Some u) :> ViewModelBase

        roleViewModel <- Some vm
        this.CurrentViewModel <- vm
        if navItems.Count > 0 then
            this.SelectedNavItem <- navItems.[0]

    and onLoginSuccess (user: UserAccount) =
        navigateToRoleHome user

    do showLogin()

    member _.NavItems = navItems

    member _.SelectedNavItem
        with get () = selectedNavItem
        and set v =
            this.SetProperty(&selectedNavItem, v) |> ignore
            if not (obj.ReferenceEquals(v, null)) then
                this.HeaderTitle <- v.Title
                match roleViewModel with
                | Some rvm ->
                    rvm.SetSection(v.Key)
                    this.CurrentViewModel <- rvm
                | None -> ()

    member _.CurrentViewModel with get () = currentViewModel and set v = this.SetProperty(&currentViewModel, v) |> ignore
    member _.IsLoggedIn with get () = isLoggedIn and set v = this.SetProperty(&isLoggedIn, v) |> ignore
    member _.HeaderTitle with get () = headerTitle and set v = this.SetProperty(&headerTitle, v) |> ignore
    member _.UserNameDisplay with get () = userNameDisplay and set v = this.SetProperty(&userNameDisplay, v) |> ignore
    member _.UserRoleDisplay with get () = userRoleDisplay and set v = this.SetProperty(&userRoleDisplay, v) |> ignore

    member _.OpenProfileCommand =
        ActionCommand(fun _ ->
            match currentUser with
            | Some u ->
                this.HeaderTitle <- "Tài khoản Cá nhân"
                this.CurrentViewModel <- (ProfileViewModel(u, fun updated ->
                    currentUser <- Some updated
                    this.UserNameDisplay <- updated.FullName
                    this.UserRoleDisplay <- updated.RoleDisplay
                ) :> ViewModelBase)
            | None -> ()
        )

    member _.LogoutCommand =
        ActionCommand(fun _ ->
            match currentUser with
            | Some u -> BusinessService.logAudit u.Username u.Role "ĐĂNG XUẤT" "User" (string u.Id) "Đăng xuất khỏi hệ thống."
            | None -> ()
            showLogin()
        )
