// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;

namespace CoreMidiSample.UnitTests;

[TestFixture]
public class DovregubbensHallMidiTests {
	static readonly string MidiFile = Path.Combine (TestContext.CurrentContext.TestDirectory, "DovregubbensHall.mid");

	[Test]
	public void CompleteReferencePerformanceIsBundled ()
	{
		var midi = File.ReadAllBytes (MidiFile);
		Assert.That (midi.Length, Is.EqualTo (12194));
		Assert.That (Convert.ToHexString (SHA256.HashData (midi)).ToLowerInvariant (),
			Is.EqualTo ("ad7179f77214185347df62bfacadf0f67667f7ea766e8f3d5cd4c6422326d470"));
		Assert.That (midi [0..4], Is.EqualTo (new byte [] { 0x4d, 0x54, 0x68, 0x64 }));
		Assert.That (midi [8..14], Is.EqualTo (new byte [] { 0, 1, 0, 3, 1, 128 }),
			"Expected format 1, three tracks, and 384 ticks per quarter note.");
	}
}
