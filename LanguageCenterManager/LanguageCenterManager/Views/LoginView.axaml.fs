namespace LanguageCenterManager.Views

open Avalonia.Controls
open Avalonia.Markup.Xaml

type LoginView () as this =
    inherit UserControl ()
    do AvaloniaXamlLoader.Load(this)
