namespace LanguageCenterManager.Views

open Avalonia.Controls
open Avalonia.Markup.Xaml

type TeacherView () as this =
    inherit UserControl ()
    do AvaloniaXamlLoader.Load(this)
