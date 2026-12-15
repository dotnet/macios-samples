---
name: .NET for iOS - Use a .NET library from Swift and Objective-C
description: "Builds a .NET library as a native framework (an Apple native host), and uses it from a SwiftUI app, a widget and an Objective-C tool."
page_type: sample
languages:
- csharp
- swift
- objc
products:
- dotnet-macios
urlFragment: applenativehost
---

# Apple native host

This sample shows how to build a .NET library as a native framework that
Swift and Objective-C code can use, without writing a .NET app.

The sample contains:

| Directory      | Contents                                                                                          |
|----------------|---------------------------------------------------------------------------------------------------|
| `QuoteLibrary` | A .NET class library (C#) for iOS, tvOS, Mac Catalyst and macOS, built as `QuoteLibrary.framework`. |
| `SwiftUIApp`   | An Xcode project with a SwiftUI app (iOS and macOS) and a widget extension that use the framework.  |
| `ObjCApp`      | An Xcode project with a macOS command-line tool, written in Objective-C, that uses the framework.  |

The library shows the two ways to expose .NET code:

* C functions: public static methods with the `[UnmanagedCallersOnly (EntryPoint = "...")]`
  attribute (see [Exports.cs](QuoteLibrary/Exports.cs)). The functions use numbers, enums,
  structs, UTF-8 strings and a callback.
* Objective-C classes: public `NSObject` subclasses (see [QuoteBook.cs](QuoteLibrary/QuoteBook.cs)).
  Methods and properties with the `[Export]` attribute are exposed, with nullability
  from the C# nullable annotations.

The library also has a resource (`quotes.txt`), which is copied into the
framework. The library loads it from the framework's bundle, because
`NSBundle.MainBundle` is the bundle of the app (or the app extension) that
uses the framework.

## Requirements

* A Mac with Xcode.
* The .NET 12 SDK, with the `ios`, `tvos`, `maccatalyst` and `macos` workloads.
  The `BuildAppleNativeHost` target is new in .NET 12.

## Build the framework

```shell
$ dotnet build QuoteLibrary/QuoteLibrary.csproj -t:BuildAppleNativeHost -c Release
```

The library targets several platforms, so this builds it for every platform and
puts all of them in a single `QuoteLibrary/bin/Release/QuoteLibrary.xcframework`,
which the Xcode projects reference. Pass `-f net12.0-ios` (for example) to build
for one platform only; the output is then in `QuoteLibrary/bin/Release/net12.0-ios/`.

The build also writes a `host-manifest.json` file next to the xcframework. It
describes the framework (module name, bundle identifier, platforms, minimum OS
versions, and the files the app must embed), for tools that integrate the
framework into an Xcode project.

### Use a local build of .NET for iOS

To try the sample with a local build of [dotnet/macios](https://github.com/dotnet/macios)
(before the feature is released), use the `dotnet` executable in the local
build, and add the feed with the .NET 12 daily packages:

```shell
$ /path/to/macios/builds/downloads/dotnet/dotnet build QuoteLibrary/QuoteLibrary.csproj -t:BuildAppleNativeHost -c Release -p:RestoreAdditionalProjectSources=https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet12/nuget/v3/index.json
```

## Use the framework

Build the framework first, then open `SwiftUIApp/QuotesApp.xcodeproj` or
`ObjCApp/QuotesTool.xcodeproj` in Xcode, and run it.

To use the framework in your own Xcode project:

1. Add `QuoteLibrary.xcframework` to the app target, with **Embed & Sign**. App
   extensions link with the framework, but don't embed it (**Do Not Embed**):
   the app's copy is used.
2. Import the framework: `import QuoteLibrary` in Swift, or
   `#import <QuoteLibrary/QuoteLibrary.h>` in Objective-C.
3. Start .NET once, on the main thread, before using anything else in the framework.
   Each process must do this, so an app extension must start .NET too.

   ```swift
   try DotNetHost.initialize()
   ```

   ```objc
   if (dotnet_host_initialize_default () != DotNetHostStatusSuccess)
       NSLog (@"Failed to start .NET: %s", dotnet_host_get_last_error ());
   ```

   `DotNetHost.initialize()` is `@MainActor`, and throws a `DotNetHostError` if .NET
   can't start. In `App.init` (or an app delegate) you can call it directly; in
   top-level code (`main.swift`) use `MainActor.assumeIsolated { ... }`.

4. Call the C functions and use the Objective-C classes. Memory that a C function
   returns (for example a UTF-8 string created with `Marshal.StringToCoTaskMemUTF8`)
   must be freed with `dotnet_host_free`. Objective-C objects (such as `NSString`)
   are managed by ARC as usual.

The framework's minimum OS versions come from the `SupportedOSPlatformVersion`
property in [QuoteLibrary.csproj](QuoteLibrary/QuoteLibrary.csproj). The default
is the newest OS version, so set it: the deployment target of the Xcode project
must be the same or higher.

If the library references dynamic frameworks or libraries (for example from a
NuGet package), they aren't included in the framework: add them to the Xcode
project and embed them in the app too. Static libraries are linked into the
framework.

XML documentation comments (`<summary>`) are copied into the framework's header
when `GenerateDocumentationFile` is `true`, so Xcode shows them.

## Limitations

* The framework contains the .NET runtime, so an app (with its extensions) can only
  use one .NET framework.
* Swift and Objective-C code can't subclass the exposed Objective-C classes.
* Exceptions must not escape the exported C functions, because that terminates the
  process. Catch them and return an error value instead.
* Xcode doesn't build the .NET project: build the framework first.
* Building the framework requires a Mac.
