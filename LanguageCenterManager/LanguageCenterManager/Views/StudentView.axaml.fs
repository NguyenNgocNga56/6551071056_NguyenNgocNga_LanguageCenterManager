namespace LanguageCenterManager.Views

open Avalonia.Controls
open Avalonia.Markup.Xaml

type StudentView () as this =
    inherit UserControl ()
    do AvaloniaXamlLoader.Load(this)
