// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Foundation;
using ObjCRuntime;

namespace QuoteLibrary;

/// <summary>A collection of quotes.</summary>
//
// A public NSObject subclass is exposed to Swift and Objective-C as an Objective-C class,
// with the methods and properties that have the [Export] attribute.
// Swift and Objective-C code can't subclass it.
[Register ("QLQuoteBook")]
public class QuoteBook : NSObject {
	static Quote []? quotes;

	internal static Quote [] Quotes => quotes ??= LoadQuotes ();

	// Resources are copied into the framework, so load them from the framework's bundle:
	// NSBundle.MainBundle is the app's (or app extension's) bundle.
	static Quote [] LoadQuotes ()
	{
		var bundle = NSBundle.FromClass (new Class (typeof (QuoteBook)));
		var path = bundle.PathForResource ("quotes", "txt") ?? throw new FileNotFoundException ("Couldn't find quotes.txt in the framework's bundle.");
		return File.ReadAllLines (path)
			.Where (line => line.Contains ('|'))
			.Select (line => line.Split ('|'))
			.Select (parts => new Quote (parts [0], parts [1]))
			.ToArray ();
	}

	/// <summary>The number of quotes.</summary>
	[Export ("count")]
	public nint Count => Quotes.Length;

	/// <summary>Returns the text of a quote.</summary>
	[Export ("textAtIndex:")]
	public string GetText (nint index) => Quotes [index].Text;

	/// <summary>Returns the author of a quote.</summary>
	[Export ("authorAtIndex:")]
	public string GetAuthor (nint index) => Quotes [index].Author;

	/// <summary>A different quote every day, with its author.</summary>
	[Export ("quoteOfTheDay")]
	public string QuoteOfTheDay {
		get {
			var quote = Quotes [DateTime.Now.DayOfYear % Quotes.Length];
			return $"{quote.Text} ({quote.Author})";
		}
	}

	/// <summary>Returns the quotes that contain the text, or whose author contains the text.</summary>
	[Export ("searchFor:")]
	public string [] Search (string text)
	{
		return Quotes
			.Where (q => q.Text.Contains (text, StringComparison.OrdinalIgnoreCase) || q.Author.Contains (text, StringComparison.OrdinalIgnoreCase))
			.Select (q => q.Text)
			.ToArray ();
	}

	/// <summary>A description of the .NET runtime.</summary>
	[Export ("runtimeDescription")]
	public string RuntimeDescription => $"{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} on {System.Runtime.InteropServices.RuntimeInformation.OSDescription}";
}

record Quote (string Text, string Author);
