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

	[Test]
	public void ProgramChangesCanBeRemovedWithoutChangingEventTiming ()
	{
		byte [] midi = {
			0x4d, 0x54, 0x68, 0x64, 0, 0, 0, 6, 0, 0, 0, 1, 0, 96,
			0x4d, 0x54, 0x72, 0x6b, 0, 0, 0, 21,
			0, 0xc0, 5,
			10, 0x90, 60, 64,
			5, 62, 64,
			7, 0xc0, 6,
			20, 0x80, 60, 0,
			0, 0xff, 0x2f, 0,
		};
		byte [] expected = {
			0x4d, 0x54, 0x68, 0x64, 0, 0, 0, 6, 0, 0, 0, 1, 0, 96,
			0x4d, 0x54, 0x72, 0x6b, 0, 0, 0, 16,
			10, 0x90, 60, 64,
			5, 0x90, 62, 64,
			27, 0x80, 60, 0,
			0, 0xff, 0x2f, 0,
		};

		Assert.That (MidiFileProgramChangeFilter.RemoveProgramChanges (midi), Is.EqualTo (expected));
	}
}
