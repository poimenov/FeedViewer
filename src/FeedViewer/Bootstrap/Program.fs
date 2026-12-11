module Program

open System
open System.Globalization
open System.IO
open Microsoft.Extensions.Configuration
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Logging
open Microsoft.Extensions.Options
open Microsoft.FluentUI.AspNetCore.Components
open log4net.Config
open Photino.Blazor
open FeedViewer.Infrastructure
open FeedViewer.Data
open Microsoft.Extensions.Localization
open FeedViewer.Domain

[<STAThread>]
[<EntryPoint>]
let main args =
    let DATA_DIRECTORY = "DATA_DIRECTORY"
    let builder = PhotinoBlazorAppBuilder.CreateDefault args

    let configuration =
        ConfigurationBuilder()
            .SetBasePath(AppSettings.AssemblyFolderPath)
            .AddJsonFile(Path.Combine(AppSettings.AssemblyFolderPath, AppSettings.AppConfigFileName), true, true)
            .Build()

    builder.Services.AddFunBlazorWasm() |> ignore
    builder.Services.AddFluentUIComponents() |> ignore

    builder.Services.AddLogging(fun logging ->
        logging.ClearProviders().AddLog4Net().AddFilter("System.Net.Http.HttpClient", LogLevel.Warning)
        |> ignore<ILoggingBuilder>)
    |> ignore

    builder.Services.AddLocalization(fun options -> options.ResourcesPath <- "Resources")
    |> ignore

    builder.Services.AddTransient<IStringLocalizer<SharedResources>>(fun serviceProvider ->
        let factory = serviceProvider.GetRequiredService<IStringLocalizerFactory>()
        let localizer = factory.Create typeof<SharedResources>

        CultureAwareStringLocalizer<SharedResources>(localizer, fun () -> AppSettings.ActiveCulture)
        :> IStringLocalizer<SharedResources>)
    |> ignore

    builder.Services.AddSingleton<IConfiguration> configuration |> ignore
    builder.Services.Configure<AppSettings> configuration |> ignore

    builder.Services.AddSingleton<IProcessLauncher, ProcessLauncherService>()
    |> ignore

    builder.Services.AddSingleton<ILinkOpeningService, LinkOpeningService>()
    |> ignore

    builder.Services.AddScoped<IConnectionService, ConnectionService>() |> ignore
    builder.Services.AddScoped<IDataBase, DataBase>() |> ignore
    builder.Services.AddScoped<IChannelGroups, ChannelGroups>() |> ignore
    builder.Services.AddScoped<IChannels, Channels>() |> ignore
    builder.Services.AddScoped<IChannelItems, ChannelItems>() |> ignore
    builder.Services.AddScoped<ICategories, Categories>() |> ignore
    builder.Services.AddScoped<IDataAccess, DataAccess>() |> ignore
    builder.Services.AddTransient<IOpenDialogService, OpenDialogService>() |> ignore
    builder.Services.AddTransient<IHttpHandler, HttpHandler>() |> ignore
    builder.Services.AddTransient<IIconDownloader, IconDownloader>() |> ignore
    builder.Services.AddTransient<IChannelReader, ChannelReader>() |> ignore
    builder.Services.AddTransient<IServices, Services>() |> ignore

    builder.Services.AddScoped(typeof<IChannelItemActionHandler>, typeof<ChannelItemActionHandler>)
    |> ignore

    builder.Services.AddSingleton<IExportImportService, ExportImportService>()
    |> ignore

    let application = builder.Build()

    application.Services.GetRequiredService<IDataBase>().CreateDatabaseIfNotExists()

    application.RootComponents.AddFunBlazor("#app", FeedViewer.UI.App.main)
    |> ignore

    AppDomain.CurrentDomain.SetData("DataDirectory", AppSettings.AppDataPath)
    Environment.SetEnvironmentVariable(DATA_DIRECTORY, AppSettings.AppDataPath)
    FileInfo AppSettings.LogConfigPath |> XmlConfigurator.Configure |> ignore

    let logger = application.Services.GetRequiredService<ILogger<_>>()
    logger.LogInformation "Starting application"
    let settings = application.Services.GetRequiredService<IOptions<AppSettings>>()
    settings.Value.ApplyCulture()

    let minWindowWidth = 1024
    let minWindowHeight = 768

    application.MainWindow
        .SetMinWidth(minWindowWidth)
        .SetMinHeight(minWindowHeight)
        .SetSize(max settings.Value.WindowWidth minWindowWidth, max settings.Value.WindowHeight minWindowHeight)
        .SetIconFile(Path.Combine(AppSettings.WwwRootFolderName, AppSettings.FavIconFileName))
        .SetTitle(AppSettings.ApplicationName)
        .RegisterWindowClosingHandler(fun _ _ ->
            match application.Services.GetRequiredService<IChannelItems>().Delete() with
            | Ok() -> ()
            | Error ex -> logger.LogError(ex, "Error deleting marked items on window closing")

            false)
    |> ignore

    AppDomain.CurrentDomain.UnhandledException.Add(fun e ->
        let ex = e.ExceptionObject :?> Exception
        application.Services.GetRequiredService<ILogger<_>>().LogError(ex, ex.Message)
        application.MainWindow.ShowMessage(ex.Message, "Error") |> ignore)

    application.Run()
    0
