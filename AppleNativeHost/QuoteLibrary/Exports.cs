// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Runtime.InteropServices;

namespace QuoteLibrary;

// Enums and structs used by exported functions are declared in the framework's header,
// prefixed with the module name (QuoteLibrary_Length, QuoteLibrary_Statistics).
/// <summary>How long a quote is.</summary>
public enum Length : int {
	/// <summary>Less than 30 characters.</summary>
	Short = 0,
	/// <summary>Between 30 and 50 characters.</summary>
	Medium = 1,
	/// <summary>50 characters or more.</summary>
	Long = 2,
}

/// <summary>Statistics about the quotes.</summary>
public struct Statistics {
	/// <summary>The number of quotes.</summary>
	public int QuoteCount;
	/// <summary>The number of authors.</summary>
	public int AuthorCount;
	/// <summary>The average number of characters in a quote.</summary>
	public double AverageLength;
}

// Public static methods with [UnmanagedCallersOnly (EntryPoint = "...")] are exposed as C functions.
//
// Exceptions must not escape these methods (an unhandled exception terminates the process),
// so catch them and return an error value instead.
/// <summary>The C functions.</summary>
public static class Exports {
	/// <summary>Returns the number of quotes.</summary>
	[UnmanagedCallersOnly (EntryPoint = "quotes_count")]
	public static int Count ()
	{
		return QuoteBook.Quotes.Length;
	}

	/// <summary>Returns the text of a quote as a UTF-8 string, or NULL if the index is out of range. Free the string with dotnet_host_free.</summary>
	[UnmanagedCallersOnly (EntryPoint = "quotes_copy_text")]
	public static unsafe byte* CopyText (int index)
	{
		if (index < 0 || index >= QuoteBook.Quotes.Length)
			return null;
		return (byte*) Marshal.StringToCoTaskMemUTF8 (QuoteBook.Quotes [index].Text);
	}

	/// <summary>Returns the length category of a quote.</summary>
	[UnmanagedCallersOnly (EntryPoint = "quotes_get_length")]
	public static Length GetLength (int index)
	{
		var length = QuoteBook.Quotes [Math.Clamp (index, 0, QuoteBook.Quotes.Length - 1)].Text.Length;
		return length switch {
			< 30 => Length.Short,
			< 50 => Length.Medium,
			_ => Length.Long,
		};
	}

	/// <summary>Counts the words in a UTF-8 string, or returns -1 if the string isn't valid.</summary>
	[UnmanagedCallersOnly (EntryPoint = "quotes_count_words")]
	public static unsafe int CountWords ([In] byte* utf8Text) // [In] makes it 'const uint8_t *' in the header
	{
		try {
			var text = Marshal.PtrToStringUTF8 ((IntPtr) utf8Text) ?? string.Empty;
			return text.Split ((char []?) null, StringSplitOptions.RemoveEmptyEntries).Length;
		} catch {
			return -1;
		}
	}

	/// <summary>Returns statistics about the quotes.</summary>
	[UnmanagedCallersOnly (EntryPoint = "quotes_get_statistics")]
	public static Statistics GetStatistics ()
	{
		var quotes = QuoteBook.Quotes;
		return new Statistics {
			QuoteCount = quotes.Length,
			AuthorCount = quotes.Select (q => q.Author).Distinct ().Count (),
			AverageLength = quotes.Average (q => q.Text.Length),
		};
	}

	/// <summary>Calls the callback once for each quote with the index and the length of the quote, and returns the sum of the values the callback returns.</summary>
	[UnmanagedCallersOnly (EntryPoint = "quotes_sum")]
	public static unsafe int Sum (delegate* unmanaged<int, int, int> callback)
	{
		var sum = 0;
		var quotes = QuoteBook.Quotes;
		for (var i = 0; i < quotes.Length; i++)
			sum += callback (i, quotes [i].Text.Length);
		return sum;
	}
}
