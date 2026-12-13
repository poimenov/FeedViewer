[<AutoOpen>]
module FeedViewer.Infrastructure.Services

open System
open System.Diagnostics
open System.IO
open System.Xml.Linq
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.Logging
open FSharp.Data
open CodeHollow.FeedReader
open Microsoft.FluentUI.AspNetCore.Components
open Microsoft.AspNetCore.Components
open Microsoft.Extensions.Localization
open Microsoft.Extensions.Options
open FeedViewer.Domain.Models
open FeedViewer.Data.DataAccess
open System.Globalization
open System.Net.Http


module IconUtilities =
    let getExtension (fileBytes: byte array) =
        if fileBytes.Length >= 4 then
            if fileBytes[0] = 0xFFuy && fileBytes[1] = 0xD8uy then
                Some ".jpg"
            elif
                fileBytes[0] = 0x89uy
                && fileBytes[1] = 0x50uy
                && fileBytes[2] = 0x4Euy
                && fileBytes[3] = 0x47uy
            then
                Some ".png"
            elif fileBytes[0] = 0x47uy && fileBytes[1] = 0x49uy && fileBytes[2] = 0x46uy then
                Some ".gif"
            elif
                fileBytes[0] = 0x00uy
                && fileBytes[1] = 0x00uy
                && fileBytes[2] = 0x01uy
                && fileBytes[3] = 0x00uy
            then
                Some ".ico"
            elif fileBytes[0] = 0x42uy && fileBytes[1] = 0x4Duy then
                Some ".bmp"
            elif
                fileBytes[0] = 0x57uy
                && fileBytes[1] = 0x45uy
                && fileBytes[2] = 0x42uy
                && fileBytes[3] = 0x50uy
            then
                Some ".webp"
            else
                None
        else
            None

type IProcessLauncher =
    abstract member Start: ProcessStartInfo -> unit

type ProcessLauncherService() =
    interface IProcessLauncher with
        member _.Start(startInfo) =
            use proc = Process.Start(startInfo)
            ()

type ILinkOpeningService =
    abstract member OpenUrl: url: string -> unit

type LinkOpeningService(logger: ILogger<LinkOpeningService>, processLauncher: IProcessLauncher) =

    let tryResolveTarget (input: string) =
        if Path.IsPathFullyQualified(input) then
            Some(Path.GetFullPath(input))
        else
            match Uri.TryCreate(input, UriKind.Absolute) with
            | true, uri when
                (uri.Scheme = Uri.UriSchemeHttp || uri.Scheme = Uri.UriSchemeHttps)
                && String.IsNullOrEmpty uri.UserInfo
                ->
                Some(uri.AbsoluteUri)
            | _ -> None

    interface ILinkOpeningService with
        member _.OpenUrl url =
            if String.IsNullOrWhiteSpace url || url <> url.Trim() then
                logger.LogWarning "Refusing to open an invalid or unsupported URL"
            else
                match tryResolveTarget url with
                | Some target ->
                    try
                        let startInfo = ProcessStartInfo(FileName = target, UseShellExecute = true)
                        processLauncher.Start startInfo
                    with ex ->
                        Debug.WriteLine ex
                        logger.LogError(ex, "Error while opening url = {url}", url)
                | None -> logger.LogWarning "Refusing to open an invalid or unsupported URL"

type IExportImportService =
    abstract member Export: string -> Result<unit, exn>
    abstract member Import: string -> Result<unit, exn>

type ExportImportService(channelGroups: IChannelGroups, channels: IChannels, logger: ILogger<ExportImportService>) =
    interface IExportImportService with
        member this.Export(filePath: string) =
            if
                String.IsNullOrEmpty filePath
                || Path.GetExtension filePath <> ".opml"
                || String.IsNullOrEmpty(Path.GetDirectoryName filePath)
                || not (Directory.Exists(Path.GetDirectoryName filePath))
            then
                Ok()
            else
                match channels.GetAll(), channelGroups.GetAll() with
                | Error ex, _ ->
                    logger.LogError(ex, "Error getting channels for OPML export")
                    Error ex
                | _, Error ex ->
                    logger.LogError(ex, "Error getting channel groups for OPML export")
                    Error ex
                | Ok allChannels, Ok allGroups ->
                    if allChannels.IsEmpty then
                        Ok()
                    else
                        try
                            let getOutline (channel: Channel) =
                                new XElement(
                                    "outline",
                                    new XAttribute("type", "rss"),
                                    new XAttribute("text", channel.Title),
                                    new XAttribute("title", channel.Title),
                                    new XAttribute("xmlUrl", channel.Url),
                                    new XAttribute("htmlUrl", defaultArg channel.Link "")
                                )

                            let getGroupOutlines (groupId: int) =
                                allChannels
                                |> List.filter (fun c -> c.GroupId = Some groupId)
                                |> List.map getOutline

                            let getOutlines =
                                allChannels |> List.filter (fun c -> c.GroupId.IsNone) |> List.map getOutline

                            let getOutlineGroups =
                                allGroups
                                |> List.map (fun g ->
                                    new XElement(
                                        "outline",
                                        new XAttribute("text", g.Name),
                                        new XAttribute("title", g.Name),
                                        getGroupOutlines g.Id
                                    ))

                            let head = new XElement("head", new XElement("title", "FeedViewer"))
                            let body = new XElement("body", getOutlineGroups, getOutlines)

                            let doc =
                                new XDocument(new XElement("opml", new XAttribute("version", "1.0"), head, body))

                            doc.Save filePath
                            Ok()
                        with ex ->
                            logger.LogError(ex, "Error saving OPML file {FilePath}", filePath)
                            Error ex

        member this.Import(filePath: string) =
            if
                String.IsNullOrEmpty filePath
                || Path.GetExtension filePath <> ".opml"
                || not (File.Exists filePath)
            then
                Ok()
            else
                try
                    let doc = XDocument.Load filePath

                    let attrValue (el: XElement) (name: string) =
                        let a = el.Attribute(XName.Get name)
                        if isNull a then String.Empty else a.Value

                    let importChannel (groupId: int option, channel: XElement) =
                        let title = attrValue channel "text"
                        let xmlUrl = attrValue channel "xmlUrl"
                        let htmlUrl = attrValue channel "htmlUrl"

                        match
                            channels.Create(
                                new Channel(
                                    id = 0,
                                    groupId = groupId,
                                    title = title,
                                    description = (if String.IsNullOrWhiteSpace title then None else Some title),
                                    link =
                                        (if String.IsNullOrWhiteSpace htmlUrl then
                                             None
                                         else
                                             Some htmlUrl),
                                    url = (if String.IsNullOrWhiteSpace xmlUrl then "" else xmlUrl),
                                    imageUrl = None,
                                    language = None
                                )
                            )
                        with
                        | Ok _ -> ()
                        | Error ex -> logger.LogError(ex, "Error importing channel {Url}", xmlUrl)

                    let opml = doc.Element(XName.Get "opml")

                    if isNull opml then
                        Ok()
                    else
                        let body = opml.Element(XName.Get "body")

                        if isNull body then
                            Ok()
                        else
                            body.Elements(XName.Get "outline")
                            |> Seq.filter (fun e ->
                                e.Attributes() |> Seq.exists (fun a -> a.Name.LocalName = "xmlUrl") |> not)
                            |> Seq.iter (fun group ->
                                let groupName = attrValue group "text"

                                match channelGroups.Create(new ChannelGroup(id = 0, name = groupName)) with
                                | Ok groupId ->
                                    group.Elements(XName.Get "outline")
                                    |> Seq.filter (fun e -> attrValue e "type" = "rss")
                                    |> Seq.iter (fun channel -> importChannel (Some groupId, channel))
                                | Error ex ->
                                    logger.LogError(
                                        ex,
                                        "Error creating channel group {GroupName} during import",
                                        groupName
                                    ))

                            body.Elements(XName.Get "outline")
                            |> Seq.filter (fun e -> e.Attributes() |> Seq.exists (fun a -> a.Name.LocalName = "xmlUrl"))
                            |> Seq.iter (fun channel -> importChannel (None, channel))

                            Ok()
                with ex ->
                    logger.LogError(ex, "Error importing OPML file {FilePath}", filePath)
                    Error ex

type IOpenDialogService =
    abstract member OpenFile:
        ?title: string * ?defaultPath: string * ?multiSelect: bool * ?filters: (struct (string * string array)) array ->
            string array

    abstract member OpenFolder: ?title: string * ?defaultPath: string * ?multiSelect: bool -> string array

type OpenDialogService(app: Photino.Blazor.PhotinoBlazorApp) =
    interface IOpenDialogService with
        member this.OpenFile(title, defaultPath, multiSelect, filters) =
            app.MainWindow.ShowOpenFile(
                Option.toObj title,
                Option.toObj defaultPath,
                Option.defaultValue false multiSelect,
                Option.toObj filters
            )

        member this.OpenFolder(title, defaultPath, multiSelect) =
            app.MainWindow.ShowOpenFolder(
                Option.toObj title,
                Option.toObj defaultPath,
                Option.defaultValue false multiSelect
            )

type IHttpHandler =
    abstract member GetByteArrayAsync: string -> Task<Result<byte[], Exception>>
    abstract member GetFeedUrlsFromUrlAsync: string -> Task<string[]>
    abstract member LoadFromWebAsync: string -> Task<HtmlDocument option>
    abstract member GetFeedAsync: string -> Task<Feed option>



type HttpHandler(options: IOptions<AppSettings>, logger: ILogger<IHttpHandler>) =
    [<Literal>]
    let USER_AGENT =
        "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36"

    [<Literal>]
    let USER_AGENT_HEADER_NAME = "User-Agent"

    let timeout = options.Value.TimeOut

    interface IHttpHandler with
        member this.GetByteArrayAsync(url: string) : Task<Result<byte[], Exception>> =
            async {
                try
                    let! response =
                        Http.AsyncRequestStream(
                            url = url,
                            headers = [| (USER_AGENT_HEADER_NAME, USER_AGENT) |],
                            httpMethod = "GET",
                            timeout = timeout
                        )

                    if response.StatusCode <> 200 then
                        return Error(Exception $"HTTP status code: {response.StatusCode}")
                    else
                        use ms = new MemoryStream()
                        do! response.ResponseStream.CopyToAsync ms |> Async.AwaitTask
                        return Ok(ms.ToArray())
                with ex ->
                    return Error ex
            }
            |> Async.StartAsTask

        member this.GetFeedUrlsFromUrlAsync(url: string) : Task<string[]> =
            async {
                try
                    let! feedUrls =
                        FeedReader
                            .GetFeedUrlsFromUrlAsync(url, true)
                            .WaitAsync(TimeSpan.FromSeconds(timeout |> int64))
                        |> Async.AwaitTask

                    return feedUrls |> Seq.map (fun f -> f.Url) |> Seq.toArray
                with
                | :? TimeoutException ->
                    logger.LogWarning("Timeout getting feed URLs from {Url}", url)
                    return [||]
                | ex ->
                    logger.LogError(ex, "Error getting feed URLs from {Url}", url)
                    return [||]
            }
            |> Async.StartAsTask


        member this.LoadFromWebAsync(url: string) : Task<HtmlDocument option> =
            async {
                try
                    let! response =
                        Http.AsyncRequestString(
                            url = url,
                            headers = [| (USER_AGENT_HEADER_NAME, USER_AGENT) |],
                            httpMethod = "GET",
                            timeout = timeout
                        )

                    return Some(HtmlDocument.Parse response)
                with ex ->
                    logger.LogError(ex, $"Error loading HTML from {url}")
                    return None
            }
            |> Async.StartAsTask

        member this.GetFeedAsync(url: string) : Task<Feed option> =
            async {
                try
                    let! response =
                        Http.AsyncRequestString(
                            url,
                            headers = [| (USER_AGENT_HEADER_NAME, USER_AGENT) |],
                            timeout = timeout
                        )

                    try
                        let doc = XDocument.Parse response
                        return Some(FeedReader.ReadFromString(doc.ToString()))
                    with ex ->
                        Debug.WriteLine $"Error parsing feed from {url}: {ex.Message}"
                        logger.LogError(ex, $"Error parsing feed from {url}")
                        return None
                with ex ->
                    Debug.WriteLine $"Error fetching feed from {url}: {ex.Message}"
                    logger.LogError(ex, $"Error fetching feed from {url}")
                    return None
            }
            |> Async.StartAsTask

type IIconDownloader =
    abstract member DownloadIconAsync: string * Uri option * Uri option -> Async<unit>
    abstract member GetIconExtension: byte[] -> string option
    abstract member SaveIconAsync: string * string * Uri option * string -> Async<unit>

type IconDownloader(http: IHttpHandler, logger: ILogger<IconDownloader>) =
    interface IIconDownloader with
        member this.DownloadIconAsync(iconName: string, imageUri: Uri option, siteUri: Uri option) : Async<unit> =
            async {
                if imageUri.IsNone && siteUri.IsNone then
                    return ()

                try
                    let iconsDirectoryPath = AppSettings.IconsDirectoryPath

                    if String.IsNullOrEmpty iconsDirectoryPath then
                        return ()

                    if not (Directory.Exists iconsDirectoryPath) then
                        Directory.CreateDirectory iconsDirectoryPath |> ignore

                    match siteUri with
                    | Some uri when Directory.GetFiles(iconsDirectoryPath, $"{uri.Host}.*").Length = 0 ->
                        if imageUri.IsNone then
                            let! html = http.LoadFromWebAsync(siteUri.Value.ToString()) |> Async.AwaitTask

                            if html.IsSome then
                                let doc = html.Value

                                let allowedHref (href: string) =
                                    let extensions = [| ".png"; ".jpg"; ".jpeg"; ".gif"; ".webp"; ".bmp"; ".ico" |]

                                    let hrefFilePath =
                                        if href.Contains("?") then
                                            href.Substring(0, href.IndexOf("?"))
                                        else
                                            href

                                    extensions |> Array.exists (fun ext -> hrefFilePath.EndsWith(ext))

                                let links =
                                    doc.Descendants [ "link" ]
                                    |> Seq.filter (fun x ->
                                        (x.HasAttribute("rel", "icon")
                                         || x.HasAttribute("rel", "shortcut icon")
                                         || x.HasAttribute("rel", "apple-touch-icon"))
                                        && x.AttributeValue "href" |> allowedHref)
                                    |> Seq.toArray

                                if links.Length > 0 then
                                    do!
                                        (this :> IIconDownloader)
                                            .SaveIconAsync(
                                                iconName,
                                                links[0].AttributeValue "href",
                                                Some uri,
                                                iconsDirectoryPath
                                            )
                        else
                            do!
                                (this :> IIconDownloader)
                                    .SaveIconAsync(iconName, imageUri.Value.ToString(), None, iconsDirectoryPath)

                    | _ -> ()

                with ex ->
                    Debug.WriteLine ex

                    logger.LogError(
                        ex,
                        $"imageUri = {imageUri}, siteUri = {siteUri}, ThreadId = {Thread.CurrentThread.ManagedThreadId}"
                    )
            }

        member this.GetIconExtension(fileBytes: byte array) : string option = IconUtilities.getExtension fileBytes

        member this.SaveIconAsync
            (iconName: string, url: string, host: Uri option, iconsDirectoryPath: string)
            : Async<unit> =
            async {
                let uriToDownload =
                    match host with
                    | Some uri -> Uri(uri, url)
                    | None -> Uri(url)

                try
                    let! data = http.GetByteArrayAsync uriToDownload.AbsoluteUri |> Async.AwaitTask

                    match data with
                    | Error ex ->
                        Debug.WriteLine ex

                        logger.LogError(
                            ex,
                            $"uriToDownload = {uriToDownload.AbsoluteUri}, ThreadId = {Thread.CurrentThread.ManagedThreadId}"
                        )
                    | Ok data ->
                        if data.Length > 0 then
                            let ext = (this :> IIconDownloader).GetIconExtension data

                            if ext.IsSome then
                                let fileName = $"{iconName}{ext.Value}"
                                let filePath = Path.Combine(iconsDirectoryPath, fileName)
                                File.WriteAllBytes(filePath, data)
                with ex ->
                    Debug.WriteLine ex

                    logger.LogError(
                        ex,
                        $"uriToDownload = {uriToDownload.AbsoluteUri}, ThreadId = {Thread.CurrentThread.ManagedThreadId}"
                    )
            }

type IChannelReader =
    abstract member ReadChannelAsync: int -> Async<Channel>
    abstract member ReadGroupAsync: int -> Async<Channel array>
    abstract member ReadAllChannelsAsync: unit -> Async<Channel array>

type ChannelReader
    (
        http: IHttpHandler,
        iconDownloader: IIconDownloader,
        channels: IChannels,
        channelItems: IChannelItems,
        logger: ILogger<ChannelReader>
    ) =
    let locker = obj ()

    interface IChannelReader with
        member this.ReadChannelAsync(channelId: int) : Async<Channel> =
            async {
                let channel =
                    match channels.Get channelId with
                    | Ok(Some ch) -> ch
                    | Ok None -> failwith "Channel not found"
                    | Error ex ->
                        logger.LogError(ex, "Database error getting channel Id={ChannelId}", channelId)
                        raise ex

                let toStringOption (s: string) =
                    if String.IsNullOrWhiteSpace s then None else Some s

                try
                    Debug.WriteLine $"Start read url = {channel.Url}, ThreadId = {Thread.CurrentThread.ManagedThreadId}"

                    let! _feed =
                        async {
                            let! result = http.GetFeedAsync channel.Url |> Async.AwaitTask

                            match result with
                            | Some _ -> return result
                            | None ->
                                let link =
                                    if channel.Link.IsSome then
                                        channel.Link.Value
                                    else
                                        channel.Url

                                try
                                    let! feedLinks = http.GetFeedUrlsFromUrlAsync link |> Async.AwaitTask

                                    if feedLinks.Length > 0 then
                                        let! feedResult = http.GetFeedAsync(feedLinks[0]) |> Async.AwaitTask

                                        match feedResult with
                                        | Some _ ->
                                            channel.Url <- feedLinks[0]
                                            return feedResult
                                        | None -> return None
                                    else
                                        return None
                                with ex1 ->
                                    Debug.WriteLine $"Can't load url = {channel.Url}"
                                    Debug.WriteLine $"Exception message: {ex1.Message}"
                                    return None
                        }

                    if _feed.IsSome then
                        let feed = _feed.Value

                        let imageUrl =
                            if String.IsNullOrEmpty feed.ImageUrl then
                                None
                            else
                                match Uri.TryCreate(feed.ImageUrl, UriKind.Absolute) with
                                | true, uri -> Some uri
                                | false, _ -> None

                        let siteLink =
                            let sLink =
                                if channel.Link.IsSome then
                                    channel.Link.Value
                                else
                                    channel.Url

                            let siteLeftPart =
                                try
                                    Uri(sLink).GetLeftPart UriPartial.Authority
                                with :? UriFormatException ->
                                    logger.LogWarning $"Invalid site link '{sLink}' for channel Id={channel.Id}"
                                    sLink

                            siteLeftPart

                        let siteUri =
                            try
                                if String.IsNullOrEmpty siteLink then
                                    None
                                else
                                    Some(Uri siteLink)
                            with :? UriFormatException ->
                                None

                        do! iconDownloader.DownloadIconAsync(Uri(channel.Url).Host, imageUrl, siteUri)

                        lock locker (fun () ->
                            if not (String.IsNullOrEmpty feed.Title) then
                                channel.Title <-
                                    if Uri(channel.Url).Host = channel.Title || String.IsNullOrEmpty channel.Title then
                                        feed.Title
                                    else
                                        channel.Title

                                channel.Link <-
                                    if String.IsNullOrWhiteSpace feed.Link then
                                        Some siteLink
                                    else
                                        Some feed.Link

                                channel.Description <- toStringOption feed.Description
                                channel.ImageUrl <- toStringOption feed.ImageUrl
                                channel.Language <- toStringOption feed.Language

                                match channels.Update channel with
                                | Error ex ->
                                    logger.LogError(ex, "Database error updating channel Id={ChannelId}", channel.Id)
                                | Ok() -> ()

                                feed.Items
                                |> Seq.map (fun x ->
                                    ChannelItem(
                                        0,
                                        channel.Id,
                                        x.Id,
                                        x.Title,
                                        toStringOption x.Link,
                                        x.GetThumbnailUrl(),
                                        toStringOption x.Description,
                                        toStringOption (x.GetContent()),
                                        x.GetPublishingDate(),
                                        false,
                                        false,
                                        false,
                                        false,
                                        x.GetCategories()
                                    ))
                                |> Seq.toList
                                |> List.iter (fun item ->
                                    match channelItems.Create item with
                                    | Error ex ->
                                        logger.LogError(
                                            ex,
                                            "Database error saving item '{Title}' for channel Id={ChannelId}",
                                            item.Title,
                                            channel.Id
                                        )
                                    | Ok _ -> ()))

                        Debug.WriteLine
                            $"End read url = {channel.Url}, ThreadId = {Thread.CurrentThread.ManagedThreadId}"

                    else
                        Debug.WriteLine $"Can't load feed from url = {channel.Url}"
                        logger.LogInformation $"Can't load feed from url = {channel.Url}"

                with ex ->
                    Debug.WriteLine $"Url = {channel.Url}"
                    Debug.WriteLine ex

                    logger.LogError(ex, $"Url = {channel.Url}, ThreadId = {Thread.CurrentThread.ManagedThreadId}")

                return channel
            }

        member this.ReadAllChannelsAsync() : Async<Channel array> =
            async {
                let readChannel (id: int) =
                    async {
                        try
                            let! channel = (this :> IChannelReader).ReadChannelAsync id
                            return Some channel
                        with ex ->
                            logger.LogError(
                                ex,
                                $"Error reading channel with Id = {id}, ThreadId = {Thread.CurrentThread.ManagedThreadId}"
                            )

                            return None
                    }

                match channels.GetAll() with
                | Error ex ->
                    logger.LogError(ex, "Database error getting all channels for sync")
                    return [||]
                | Ok allChannels ->
                    let! results =
                        allChannels
                        |> Seq.map (fun c -> c.Id)
                        |> Seq.map readChannel
                        |> fun computations -> Async.Parallel(computations, maxDegreeOfParallelism = 4)

                    return results |> Array.choose id
            }

        member this.ReadGroupAsync(groupId: int) : Async<Channel array> =
            async {
                let readChannel (id: int) =
                    async {
                        try
                            let! channel = (this :> IChannelReader).ReadChannelAsync id
                            return Some channel
                        with ex ->
                            logger.LogError(
                                ex,
                                $"Error reading channel with Id = {id}, ThreadId = {Thread.CurrentThread.ManagedThreadId}"
                            )

                            return None
                    }

                match channels.GetByGroupId(Some groupId) with
                | Error ex ->
                    logger.LogError(ex, "Database error getting channels for group Id={GroupId}", groupId)
                    return [||]
                | Ok groupChannels ->
                    let! results =
                        groupChannels
                        |> Seq.map (fun c -> c.Id)
                        |> Seq.map readChannel
                        |> fun computations -> Async.Parallel(computations, maxDegreeOfParallelism = 4)

                    return results |> Array.choose id
            }

type ChannelId =
    | AllUnread
    | ReadLater
    | Starred
    | RecentlyRead
    | ByGroupId of int
    | ByChannelId of int
    | ByCategoryId of int
    | BySearchString of string

type ChannelItemActionState =
    { IsRead: bool
      IsReadLater: bool
      IsFavorite: bool
      IsDeleted: bool }

type IChannelItemActionHandler =
    abstract member SetRead: ChannelItem * bool -> ChannelItemActionState
    abstract member SetReadLater: ChannelItem * bool -> ChannelItemActionState
    abstract member SetFavorite: ChannelItem * bool -> ChannelItemActionState
    abstract member Delete: ChannelItem -> ChannelItemActionState
    abstract member MarkAllRead: ChannelId -> unit

let getActionState (item: ChannelItem) =
    { IsRead = item.IsRead
      IsReadLater = item.IsReadLater
      IsFavorite = item.IsFavorite
      IsDeleted = item.IsDeleted }

let setRead (item: ChannelItem) (isRead: bool) =
    item.IsRead <- isRead

    { getActionState item with
        IsRead = isRead }

let setReadLater (item: ChannelItem) (isReadLater: bool) =
    item.IsReadLater <- isReadLater

    { getActionState item with
        IsReadLater = isReadLater }

let setFavorite (item: ChannelItem) (isFavorite: bool) =
    item.IsFavorite <- isFavorite

    { getActionState item with
        IsFavorite = isFavorite }

let deleteItem (item: ChannelItem) =
    item.IsDeleted <- true
    item.IsRead <- true

    { getActionState item with
        IsDeleted = true
        IsRead = true }

type ChannelItemActionHandler(channelItems: IChannelItems) =
    let logIfError (operation: string) (res: Result<unit, exn>) =
        match res with
        | Ok() -> ()
        | Error ex -> Debug.WriteLine $"Database error during {operation}: {ex}"

    interface IChannelItemActionHandler with
        member this.SetRead(item, isRead) =
            let state = setRead item isRead

            channelItems.SetRead(item.Id, isRead)
            |> logIfError $"SetRead({item.Id}, {isRead})"

            state

        member this.SetReadLater(item, isReadLater) =
            let state = setReadLater item isReadLater

            channelItems.SetReadLater(item.Id, isReadLater)
            |> logIfError $"SetReadLater({item.Id}, {isReadLater})"

            state

        member this.SetFavorite(item, isFavorite) =
            let state = setFavorite item isFavorite

            channelItems.SetFavorite(item.Id, isFavorite)
            |> logIfError $"SetFavorite({item.Id}, {isFavorite})"

            state

        member this.Delete(item) =
            let state = deleteItem item

            channelItems.SetDeleted(item.Id, true)
            |> logIfError $"SetDeleted({item.Id}, true)"

            state

        member this.MarkAllRead(id) =
            match id with
            | ByChannelId channelId ->
                channelItems.SetReadByChannelId(channelId, true)
                |> logIfError $"SetReadByChannelId({channelId}, true)"
            | ByGroupId groupId ->
                channelItems.SetReadByGroupId(groupId, true)
                |> logIfError $"SetReadByGroupId({groupId}, true)"
            | AllUnread -> channelItems.SetReadAll true |> logIfError "SetReadAll(true)"
            | _ -> ()

type CultureAwareStringLocalizer<'T>(inner: IStringLocalizer, cultureProvider: unit -> CultureInfo) =
    let withCulture action =
        let currentCulture = CultureInfo.CurrentCulture
        let currentUICulture = CultureInfo.CurrentUICulture
        let culture = cultureProvider ()

        try
            CultureInfo.CurrentCulture <- culture
            CultureInfo.CurrentUICulture <- culture
            action ()
        finally
            CultureInfo.CurrentCulture <- currentCulture
            CultureInfo.CurrentUICulture <- currentUICulture

    interface IStringLocalizer with
        member _.Item
            with get (name: string) = withCulture (fun () -> inner.[name])

        member _.Item
            with get (name: string, arguments: obj array) = withCulture (fun () -> inner.[name, arguments])

        member _.GetAllStrings(includeParentCultures: bool) =
            withCulture (fun () -> inner.GetAllStrings(includeParentCultures) |> Seq.toArray :> seq<_>)

    interface IStringLocalizer<'T>

type IServices =
    abstract member ChannelReader: IChannelReader
    abstract member LinkOpeningService: ILinkOpeningService
    abstract member DialogService: IDialogService
    abstract member Navigation: NavigationManager
    abstract member Localizer: IStringLocalizer<SharedResources>
    abstract member OpenDialogService: IOpenDialogService
    abstract member NotificationService: INotificationService
    abstract member ThemeService: IThemeService
    abstract member DataAccess: IDataAccess
    abstract member Options: IOptions<AppSettings>
    abstract member ActionHandler: IChannelItemActionHandler

type Services
    (
        channelReader: IChannelReader,
        linkOpeningService: ILinkOpeningService,
        dialogService: IDialogService,
        navigation: NavigationManager,
        localizer: IStringLocalizer<SharedResources>,
        openDialogService: IOpenDialogService,
        notificationService: INotificationService,
        themeService: IThemeService,
        dataAccess: IDataAccess,
        options: IOptions<AppSettings>,
        actionHandler: IChannelItemActionHandler
    ) =
    interface IServices with
        member this.ChannelReader = channelReader
        member this.LinkOpeningService = linkOpeningService
        member this.DialogService = dialogService
        member this.Navigation: NavigationManager = navigation
        member this.Localizer: IStringLocalizer<SharedResources> = localizer
        member this.OpenDialogService: IOpenDialogService = openDialogService
        member this.NotificationService: INotificationService = notificationService
        member this.ThemeService: IThemeService = themeService
        member this.DataAccess: IDataAccess = dataAccess
        member this.Options: IOptions<AppSettings> = options
        member this.ActionHandler: IChannelItemActionHandler = actionHandler
