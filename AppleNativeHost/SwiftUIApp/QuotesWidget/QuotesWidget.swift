// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

import SwiftUI
import WidgetKit
import QuoteLibrary

// The widget extension is a separate process, so it has to start .NET too.
@main
struct QuotesWidgetBundle: WidgetBundle {
	init() {
		do {
			try DotNetHost.initialize()
		} catch {
			fatalError("Failed to start .NET: \(error)")
		}
	}

	var body: some Widget {
		QuoteOfTheDayWidget()
	}
}

struct QuoteEntry: TimelineEntry {
	let date: Date
	let quote: String
}

struct QuoteProvider: TimelineProvider {
	func placeholder(in context: Context) -> QuoteEntry {
		QuoteEntry(date: .now, quote: "Well done is better than well said.")
	}

	func getSnapshot(in context: Context, completion: @escaping (QuoteEntry) -> Void) {
		completion(currentEntry())
	}

	func getTimeline(in context: Context, completion: @escaping (Timeline<QuoteEntry>) -> Void) {
		let tomorrow = Calendar.current.date(byAdding: .day, value: 1, to: Calendar.current.startOfDay(for: .now))!
		completion(Timeline(entries: [currentEntry()], policy: .after(tomorrow)))
	}

	private func currentEntry() -> QuoteEntry {
		QuoteEntry(date: .now, quote: QLQuoteBook().quoteOfTheDay)
	}
}

struct QuoteOfTheDayWidget: Widget {
	var body: some WidgetConfiguration {
		StaticConfiguration(kind: "QuoteOfTheDay", provider: QuoteProvider()) { entry in
			Text(entry.quote)
				.font(.headline)
				.containerBackground(.fill.tertiary, for: .widget)
		}
		.configurationDisplayName("Quote of the day")
		.description("Shows a new quote every day, provided by .NET.")
		.supportedFamilies([.systemMedium, .systemLarge])
	}
}
