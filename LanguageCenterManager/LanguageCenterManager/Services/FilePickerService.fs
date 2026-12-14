namespace LanguageCenterManager.Services

open System
open System.Diagnostics
open System.IO
open Avalonia
open Avalonia.Controls.ApplicationLifetimes
open Avalonia.Platform.Storage

module FilePickerService =

    let private getTopLevel () =
        match Application.Current with
        | null -> None
        | app ->
            match app.ApplicationLifetime with
            | :? IClassicDesktopStyleApplicationLifetime as desktop when not (isNull desktop.MainWindow) ->
                Some desktop.MainWindow.StorageProvider
            | _ -> None

    let pickSaveFileAsync (title: string) (suggestedFileName: string) (filterName: string) (patterns: string list) : Async<string option> =
        async {
            match getTopLevel() with
            | None -> return None
            | Some sp ->
                let fileType = FilePickerFileType(filterName, Patterns = patterns)
                let opts = FilePickerSaveOptions(Title = title, SuggestedFileName = suggestedFileName, FileTypeChoices = [| fileType |])
                let! res = sp.SaveFilePickerAsync(opts) |> Async.AwaitTask
                if isNull res then return None
                else return Some (res.Path.LocalPath)
        }

    let pickOpenFileAsync (title: string) (filterName: string) (patterns: string list) : Async<string option> =
        async {
            match getTopLevel() with
            | None -> return None
            | Some sp ->
                let fileType = FilePickerFileType(filterName, Patterns = patterns)
                let opts = FilePickerOpenOptions(Title = title, AllowMultiple = false, FileTypeFilter = [| fileType |])
                let! res = sp.OpenFilePickerAsync(opts) |> Async.AwaitTask
                if isNull res || res.Count = 0 then return None
                else return Some (res.[0].Path.LocalPath)
        }

    let openWithDefaultApp (filePath: string) =
        try
            if File.Exists filePath then
                let psi = ProcessStartInfo(filePath, UseShellExecute = true)
                Process.Start(psi) |> ignore
        with _ -> ()
