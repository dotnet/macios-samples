// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#import <Foundation/Foundation.h>
#import <QuoteLibrary/QuoteLibrary.h>

// A C function that .NET calls back (see quotes_sum).
static int32_t count_long_quotes (int32_t index, int32_t length)
{
	return length >= 40 ? 1 : 0;
}

int main (int argc, const char *argv[])
{
	@autoreleasepool {
		// Start .NET once, on the main thread, before using anything else from QuoteLibrary.
		DotNetHostStatus status = dotnet_host_initialize_default ();
		if (status != DotNetHostStatusSuccess) {
			fprintf (stderr, "Failed to start .NET (%d): %s\n", (int) status, dotnet_host_get_last_error ());
			return 1;
		}

		// C functions, exported from C# with [UnmanagedCallersOnly (EntryPoint = "...")].
		printf ("Number of quotes: %d\n", quotes_count ());

		uint8_t *text = quotes_copy_text (0);
		printf ("First quote: %s\n", (const char *) text);
		// Strings returned from .NET must be freed with dotnet_host_free.
		dotnet_host_free (text);

		switch (quotes_get_length (0)) {
		case QuoteLibrary_Length_Short: printf ("Length of the first quote: short\n"); break;
		case QuoteLibrary_Length_Medium: printf ("Length of the first quote: medium\n"); break;
		case QuoteLibrary_Length_Long: printf ("Length of the first quote: long\n"); break;
		}
		printf ("Words in 'Hello from Objective-C': %d\n", quotes_count_words ((const uint8_t *) "Hello from Objective-C"));

		QuoteLibrary_Statistics statistics = quotes_get_statistics ();
		printf ("Statistics: %d quotes by %d authors, %.1f characters on average\n", statistics.QuoteCount, statistics.AuthorCount, statistics.AverageLength);
		printf ("Long quotes: %d\n", quotes_sum (count_long_quotes));

		// QLQuoteBook is a C# class (QuoteLibrary.QuoteBook), exposed as an Objective-C class.
		QLQuoteBook *book = [[QLQuoteBook alloc] init];
		printf ("Quote of the day: %s\n", book.quoteOfTheDay.UTF8String);
		NSInteger last = book.count - 1;
		printf ("Last quote: %s (%s)\n", [book textAtIndex: last].UTF8String, [book authorAtIndex: last].UTF8String);
		for (NSString *match in [book searchFor: @"step"])
			printf ("Search result for 'step': %s\n", match.UTF8String);
		printf ("Runtime: %s\n", book.runtimeDescription.UTF8String);
	}
	return 0;
}
