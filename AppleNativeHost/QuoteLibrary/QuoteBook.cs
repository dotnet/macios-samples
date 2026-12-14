// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Foundation;
using ObjCRuntime;

namespace QuoteLibrary;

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

	[Export ("count")]
	public int Count => Quotes.Length;

	[Export ("textAtIndex:")]
	public string GetText (int index) => Quotes [index].Text;

	[Export ("authorAtIndex:")]
	public string GetAuthor (int index) => Quotes [index].Author;

	// Returns a different quote every day.
	[Export ("quoteOfTheDay")]
	public string QuoteOfTheDay {
		get {
			var quote = Quotes [DateTime.Now.DayOfYear % Quotes.Length];
			return $"{quote.Text} ({quote.Author})";
		}
	}

	[Export ("searchFor:")]
	public string [] Search (string text)
	{
		return Quotes
			.Where (q => q.Text.Contains (text, StringComparison.OrdinalIgnoreCase) || q.Author.Contains (text, StringComparison.OrdinalIgnoreCase))
			.Select (q => q.Text)
			.ToArray ();
	}

	[Export ("runtimeDescription")]
	public string RuntimeDescription => $"{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} on {System.Runtime.InteropServices.RuntimeInformation.OSDescription}";
}

record Quote (string Text, string Author);
