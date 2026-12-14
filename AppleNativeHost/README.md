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
  Methods and properties with the `[Export]` attribute are exposed.

The library also has a resource (`quotes.txt`), which is copied into the
framework. The library loads it from the framework's bundle, because
`NSBundle.MainBundle` is the bundle of the app (or the app extension) that
uses the framework.

## Requirements

* A Mac with Xcode.
* The .NET 12 SDK, with the `ios`, `tvos`, `maccatalyst` and `macos` workloads.
  The `BuildAppleNativeHost` target is new in .NET 12.

## Build the framework

Run [build-library.sh](build-library.sh):

```shell
$ ./build-library.sh
```

This builds the library once per platform:

```shell
$ dotnet build QuoteLibrary/QuoteLibrary.csproj -t:BuildAppleNativeHost -c Release -f net12.0-ios
```

and combines the frameworks for all the platforms into a single
`build/QuoteLibrary.xcframework`, which the Xcode projects reference.

These environment variables change what the script does:

* `DOTNET`: the `dotnet` executable to use.
* `PLATFORMS`: the platforms to build for (the default is `ios tvos maccatalyst macos`).
  The SwiftUI app needs `ios` and `macos`, and the Objective-C tool needs `macos`.

Any arguments to the script are passed to `dotnet build`.

### Use a local build of .NET for iOS

To try the sample with a local build of [dotnet/macios](https://github.com/dotnet/macios)
(before the feature is released), point `DOTNET` at the `dotnet` executable
in the local build, and add the feed with the .NET 12 daily packages:

```shell
$ DOTNET=/path/to/macios/builds/downloads/dotnet/dotnet ./build-library.sh -p:RestoreAdditionalProjectSources=https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet12/nuget/v3/index.json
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

4. Call the C functions and use the Objective-C classes. Strings (and other memory)
   that .NET returns must be freed with `dotnet_host_free`.

The framework's minimum OS versions come from the `SupportedOSPlatformVersion`
property in [QuoteLibrary.csproj](QuoteLibrary/QuoteLibrary.csproj). The
deployment target of the Xcode project must be the same or higher.

## Limitations

* The framework contains the .NET runtime, so an app (with its extensions) can only
  use one .NET framework.
* Swift and Objective-C code can't subclass the exposed Objective-C classes.
* Exceptions must not escape the exported C functions, because that terminates the
  process. Catch them and return an error value instead.
* Xcode doesn't build the .NET project: build the framework first.
