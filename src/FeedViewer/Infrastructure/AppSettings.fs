[<AutoOpen>]
module FeedViewer.Infrastructure.AppSettings

open System
open System.IO
open System.Reflection
open System.Globalization
open System.Threading
open System.Text.Json

type public AppSettings() =
    static let mutable activeCulture = CultureInfo.GetCultureInfo("en-US")
    let saveSemaphore = new SemaphoreSlim(1, 1)
    static member ApplicationName = "FeedViewer"
    static member FavIconFileName = "favicon.ico"
    static member DataBaseFileName = $"{AppSettings.ApplicationName}.db"
    static member CreateDatabaseScriptName = $"{AppSettings.ApplicationName}.CreateDatabase.sql"
    static member LogConfigFileName = "log4net.config"
    static member AppConfigFileName = "appsettings.json"
    static member WwwRootFolderName = "wwwroot"

    static member AppDataPath =
        Path.Combine(
            Environment.GetFolderPath Environment.SpecialFolder.LocalApplicationData,
            AppSettings.ApplicationName
        )

    static member AssemblyFolderPath = AppContext.BaseDirectory

    static member DataBasePath =
        Path.Combine(AppSettings.AppDataPath, AppSettings.DataBaseFileName)

    static member LogConfigPath =
        Path.Combine(AppSettings.AssemblyFolderPath, AppSettings.LogConfigFileName)

    static member WwwRootFolderPath =
        Path.Combine(AppSettings.AssemblyFolderPath, AppSettings.WwwRootFolderName)

    static member IconsDirectoryPath = Path.Combine(AppSettings.WwwRootFolderPath, "icons")

    static member CreateDatabaseScript =
        use stream =
            new StreamReader(
                Assembly.GetExecutingAssembly().GetManifestResourceStream AppSettings.CreateDatabaseScriptName
            )

        stream.ReadToEnd()

    member val WindowWidth: int = 1124 with get, set
    member val WindowHeight: int = 768 with get, set
    member val CultureName: string = "en-US" with get, set
    member val DefaultLimit: int = 50 with get, set
    member val TimeOut: int = 30000 with get, set
    static member ActiveCulture = activeCulture

    static member SetActiveCulture(cultureName: string) =
        activeCulture <- CultureInfo.GetCultureInfo(cultureName)

    member this.ApplyCulture() =
        let culture = CultureInfo.GetCultureInfo(this.CultureName)
        AppSettings.SetActiveCulture this.CultureName
        CultureInfo.DefaultThreadCurrentCulture <- culture
        CultureInfo.DefaultThreadCurrentUICulture <- culture
        CultureInfo.CurrentCulture <- culture
        CultureInfo.CurrentUICulture <- culture

    member this.SaveAsync() =
        task {
            do! saveSemaphore.WaitAsync()

            try
                let filePath =
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, AppSettings.AppConfigFileName)

                let options = JsonSerializerOptions(WriteIndented = true)
                let jsonString = JsonSerializer.Serialize(this, options)
                do! File.WriteAllTextAsync(filePath, jsonString)
            finally
                saveSemaphore.Release() |> ignore
        }
