// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

import SwiftUI
import QuoteLibrary

struct ContentView: View {
	// QLQuoteBook is a C# class (QuoteLibrary.QuoteBook), exposed as an Objective-C class.
	private let book = QLQuoteBook()
	@State private var text = ""

	var body: some View {
		NavigationStack {
			List {
				Section("Quote of the day") {
					Text(book.quoteOfTheDay)
				}

				Section("All quotes") {
					ForEach(0..<Int(book.count), id: \.self) { index in
						VStack(alignment: .leading) {
							Text(book.text(at: Int32(index)))
							Text("\(book.author(at: Int32(index))) · \(lengthDescription(index))")
								.font(.caption)
								.foregroundStyle(.secondary)
						}
					}
				}

				Section("Statistics") {
					let statistics = quotes_get_statistics()
					LabeledContent("Quotes", value: "\(statistics.QuoteCount)")
					LabeledContent("Authors", value: "\(statistics.AuthorCount)")
					LabeledContent("Average length", value: statistics.AverageLength.formatted(.number.precision(.fractionLength(1))))
					LabeledContent("Total length", value: "\(totalLength())")
					LabeledContent("First quote", value: firstQuote())
				}

				Section("Try it") {
					TextField("Type some words", text: $text)
					LabeledContent("Words", value: "\(countWords(text))")
					ForEach(search(text), id: \.self) { match in
						Text(match)
					}
				}

				Section("Runtime") {
					Text(book.runtimeDescription)
				}
			}
			.navigationTitle("Quotes")
		}
	}

	// The functions below call C functions exported from C#
	// with [UnmanagedCallersOnly (EntryPoint = "...")].

	private func lengthDescription(_ index: Int) -> String {
		// The constants are imported as 'Int', and the enum type as 'Int32'.
		switch Int(quotes_get_length(Int32(index))) {
		case QuoteLibrary_Length_Short: "short"
		case QuoteLibrary_Length_Medium: "medium"
		default: "long"
		}
	}

	private func countWords(_ text: String) -> Int {
		// Pass a null-terminated UTF-8 string.
		var utf8 = Array(text.utf8CString).map { UInt8(bitPattern: $0) }
		return Int(quotes_count_words(&utf8))
	}

	private func firstQuote() -> String {
		// Strings returned from .NET must be freed with dotnet_host_free.
		guard let utf8 = quotes_copy_text(0) else {
			return ""
		}
		defer { dotnet_host_free(utf8) }
		return String(cString: utf8)
	}

	private func totalLength() -> Int {
		// The callback is called once per quote, with the index and the length of the quote.
		Int(quotes_sum { index, length in length })
	}

	private func search(_ text: String) -> [String] {
		guard !text.isEmpty else {
			return []
		}
		return book.search(for: text).compactMap { $0 as? String }
	}
}
