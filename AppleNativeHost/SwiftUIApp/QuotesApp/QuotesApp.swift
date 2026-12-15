// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

import SwiftUI
import QuoteLibrary

@main
struct QuotesApp: App {
	init() {
		// Start .NET once, on the main thread, before using anything else from QuoteLibrary.
		do {
			try DotNetHost.initialize()
		} catch {
			fatalError("Failed to start .NET: \(error)")
		}
	}

	var body: some Scene {
		WindowGroup {
			ContentView()
		}
	}
}
