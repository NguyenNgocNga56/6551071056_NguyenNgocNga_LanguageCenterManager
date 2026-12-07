namespace LanguageCenterManager.Views

open Avalonia.Controls
open Avalonia.Markup.Xaml

type AdminView () as this =
    inherit UserControl ()
    do AvaloniaXamlLoader.Load(this)
