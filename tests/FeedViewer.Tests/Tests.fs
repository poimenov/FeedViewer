module Tests

open Xunit
open FeedViewer.Models
open FeedViewer.Services

[<Fact>]
let ``Description text removes html and decodes entities`` () =
    let result = TextUtilities.toPlainText "<p>Hello&nbsp;<strong>world</strong></p>"
    Assert.Equal("Hello world", result)

[<Fact>]
let ``Description text handles empty input`` () =
    Assert.Equal("", TextUtilities.toPlainText "")

let ``Icon extension recognizes common formats`` () =
    let formats =
        [ [| 0xFFuy; 0xD8uy; 0xFFuy; 0xE0uy |], ".jpg"
          [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy |], ".png"
          [| 0x47uy; 0x49uy; 0x46uy; 0x38uy |], ".gif"
          [| 0x00uy; 0x00uy; 0x01uy; 0x00uy |], ".ico"
          [| 0x42uy; 0x4Duy; 0uy; 0uy |], ".bmp"
          [| 0x57uy; 0x45uy; 0x42uy; 0x50uy |], ".webp" ]

    for bytes, expected in formats do
        Assert.Equal(Some expected, IconUtilities.getExtension bytes)

[<Fact>]
let ``Icon extension rejects unknown data`` () =
    match IconUtilities.getExtension [| 1uy; 2uy; 3uy |] with
    | None -> ()
    | Some value -> Assert.Fail($"Unexpected extension: {value}")
