#!/bin/bash -e

# Builds QuoteLibrary as a native framework for iOS, tvOS, Mac Catalyst and macOS,
# and combines the frameworks into a single xcframework (build/QuoteLibrary.xcframework),
# which the Xcode projects use.
#
# Environment variables:
#   DOTNET:    the dotnet executable to use (default: 'dotnet').
#   PLATFORMS: the platforms to build for (default: 'ios tvos maccatalyst macos').
#
# Any arguments are passed to 'dotnet build'.

cd "$(dirname "$0")"

DOTNET="${DOTNET:-dotnet}"
PLATFORMS="${PLATFORMS:-ios tvos maccatalyst macos}"
OUTPUT="$PWD/build/QuoteLibrary.xcframework"

ARGS=()
for platform in $PLATFORMS; do
	"$DOTNET" build QuoteLibrary/QuoteLibrary.csproj -t:BuildAppleNativeHost -c Release -f "net12.0-$platform" "$@"

	# BuildAppleNativeHost creates one xcframework per platform. Collect its frameworks
	# (one per platform variant, such as device and simulator) and their debug symbols.
	for slice in "$PWD/QuoteLibrary/bin/Release/net12.0-$platform/QuoteLibrary.xcframework"/*/; do
		ARGS+=(-framework "${slice}QuoteLibrary.framework")
		if [[ -d "${slice}dSYMs/QuoteLibrary.framework.dSYM" ]]; then
			ARGS+=(-debug-symbols "${slice}dSYMs/QuoteLibrary.framework.dSYM")
		fi
	done
done

rm -rf "$OUTPUT"
xcodebuild -create-xcframework "${ARGS[@]}" -output "$OUTPUT"
