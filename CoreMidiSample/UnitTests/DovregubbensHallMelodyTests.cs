// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Linq;
using CoreMidiSample;
using NUnit.Framework;

namespace CoreMidiSample.UnitTests;

[TestFixture]
public class DovregubbensHallMelodyTests {
	// The opening 8-beat statement of the theme, transcribed from a public-domain MIDI
	// performance, in its original key of B minor and its original low register:
	// B1 C#2 D2 E2 F#2 D2 F#2 | F2 C#2 F2 | E2 C2 E2 (B1=35, C#2=37, D2=38, E2=40, F#2=42, F2=41, C2=36).
	static readonly byte [] ExpectedPhrase = { 35, 37, 38, 40, 42, 38, 42, 41, 37, 41, 40, 36, 40 };

	// The rhythm of each note above, in eighth-note units (1 = eighth note, 2 = quarter note).
	static readonly int [] ExpectedPhraseUnits = { 1, 1, 1, 1, 1, 1, 2, 1, 1, 2, 1, 1, 2 };

	[Test]
	public void NotesAndDurationsHaveMatchingLength ()
	{
		Assert.That (DovregubbensHallMelody.Notes.Length, Is.EqualTo (DovregubbensHallMelody.Durations.Length));
	}

	[Test]
	public void NotesConsistOfThreeRepetitionsOfThePhrase ()
	{
		Assert.That (DovregubbensHallMelody.Notes.Length, Is.EqualTo (ExpectedPhrase.Length * 3));
	}

	[Test]
	public void FirstRepetitionMatchesThePhraseUntransposed ()
	{
		var notes = DovregubbensHallMelody.Notes [0..ExpectedPhrase.Length];
		Assert.That (notes, Is.EqualTo (ExpectedPhrase));
	}

	[Test]
	public void SecondRepetitionIsTransposedUpOneOctave ()
	{
		var notes = DovregubbensHallMelody.Notes [ExpectedPhrase.Length..(ExpectedPhrase.Length * 2)];
		var expected = new byte [ExpectedPhrase.Length];
		for (var i = 0; i < ExpectedPhrase.Length; i++)
			expected [i] = (byte) (ExpectedPhrase [i] + 12);
		Assert.That (notes, Is.EqualTo (expected));
	}

	[Test]
	public void ThirdRepetitionIsTransposedUpTwoOctaves ()
	{
		var notes = DovregubbensHallMelody.Notes [(ExpectedPhrase.Length * 2)..(ExpectedPhrase.Length * 3)];
		var expected = new byte [ExpectedPhrase.Length];
		for (var i = 0; i < ExpectedPhrase.Length; i++)
			expected [i] = (byte) (ExpectedPhrase [i] + 24);
		Assert.That (notes, Is.EqualTo (expected));
	}

	[Test]
	public void AllNotesAreWithinValidMidiRange ()
	{
		foreach (var note in DovregubbensHallMelody.Notes)
			Assert.That (note, Is.InRange ((byte) 0, (byte) 127));
	}

	[Test]
	public void DurationsMatchTheExpectedRhythmUnits ()
	{
		// Quarter notes (unit 2) should always take exactly twice as long as the eighth note
		// (unit 1) immediately following them, since both share (approximately) the same
		// per-unit tempo at that point in the accelerando.
		var durations = DovregubbensHallMelody.Durations;
		for (var i = 0; i < durations.Length; i++) {
			var units = ExpectedPhraseUnits [i % ExpectedPhraseUnits.Length];
			if (units != 2 || i == durations.Length - 1)
				continue; // The held final note is intentionally longer; skip it here.
			var quarterNoteUnitMilliseconds = (double) durations [i] / units;
			var nextEighthNoteUnitMilliseconds = (double) durations [i + 1] / ExpectedPhraseUnits [(i + 1) % ExpectedPhraseUnits.Length];
			Assert.That (quarterNoteUnitMilliseconds, Is.EqualTo (nextEighthNoteUnitMilliseconds).Within (5).Percent,
				$"Per-unit duration should be consistent across index {i} and {i + 1}");
		}
	}

	[Test]
	public void PerUnitDurationDecreasesSmoothlyAndContinuouslyAcrossTheWholeMelody ()
	{
		// The tempo should accelerate gradually note-by-note across the whole melody (a
		// continuous accelerando), not in abrupt jumps between repetitions. The per-eighth-note-
		// unit duration (which factors out the rhythm, unlike the raw note duration) should never
		// increase, except for the very last note, which is intentionally held longer for a
		// dramatic finish.
		var durations = DovregubbensHallMelody.Durations;
		double previousUnitMilliseconds = double.MaxValue;
		for (var i = 0; i < durations.Length - 1; i++) {
			var units = ExpectedPhraseUnits [i % ExpectedPhraseUnits.Length];
			var unitMilliseconds = (double) durations [i] / units;
			Assert.That (unitMilliseconds, Is.LessThanOrEqualTo (previousUnitMilliseconds),
				$"Per-unit duration should not increase at index {i}");
			previousUnitMilliseconds = unitMilliseconds;
		}
	}

	[Test]
	public void EachRepetitionsAverageDurationIsFasterThanThePrevious ()
	{
		var phraseLength = ExpectedPhrase.Length;
		var durations = DovregubbensHallMelody.Durations;
		double Average (int start) => durations [start..(start + phraseLength)].Select (d => (double) d).Average ();

		var firstRepetitionAverage = Average (0);
		var secondRepetitionAverage = Average (phraseLength);
		var thirdRepetitionAverage = Average (phraseLength * 2);

		Assert.That (secondRepetitionAverage, Is.LessThan (firstRepetitionAverage));
		Assert.That (thirdRepetitionAverage, Is.LessThan (secondRepetitionAverage));
	}

	[Test]
	public void SpeedIncreaseAcrossTheWholeMelodyIsModerate ()
	{
		// The real piece speeds up noticeably but not extremely; guard against a future change
		// re-introducing an overly aggressive accelerando. Compare the per-unit duration (which
		// factors out the rhythm) at the start and near the end of the melody.
		var durations = DovregubbensHallMelody.Durations;
		var firstUnitMilliseconds = (double) durations [0] / ExpectedPhraseUnits [0];
		var lastIndex = durations.Length - 2; // Excludes the held final note.
		var lastUnitMilliseconds = (double) durations [lastIndex] / ExpectedPhraseUnits [lastIndex % ExpectedPhraseUnits.Length];
		var speedupRatio = firstUnitMilliseconds / lastUnitMilliseconds;

		Assert.That (speedupRatio, Is.LessThanOrEqualTo (3.0));
	}

	[Test]
	public void FinalNoteIsHeldNoticeablyLongerThanThePrecedingNote ()
	{
		var durations = DovregubbensHallMelody.Durations;
		var finalNoteDuration = durations [^1];
		var secondToLastNoteDuration = durations [^2];

		// The final note is deliberately held ~3x longer than it otherwise would be, and it is
		// also a quarter note (2 eighth-note units) rather than an eighth note (1 unit) like the
		// preceding note, so the overall ratio is roughly 3*2=6x. Allow slack for rounding.
		Assert.That (finalNoteDuration, Is.GreaterThanOrEqualTo (secondToLastNoteDuration * 4));
		Assert.That (finalNoteDuration, Is.LessThanOrEqualTo (secondToLastNoteDuration * 8));
	}
}
