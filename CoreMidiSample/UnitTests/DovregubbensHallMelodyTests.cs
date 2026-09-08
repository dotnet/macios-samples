// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using CoreMidiSample;
using NUnit.Framework;

namespace CoreMidiSample.UnitTests;

[TestFixture]
public class DovregubbensHallMelodyTests {
	// D E F D | D E F D | D E F G | F E D, starting at D3=50.
	static readonly byte [] ExpectedPhrase = { 50, 52, 53, 50, 50, 52, 53, 50, 50, 52, 53, 55, 53, 52, 50 };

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
	public void SecondRepetitionIsTransposedUpOneWholeStep ()
	{
		var notes = DovregubbensHallMelody.Notes [ExpectedPhrase.Length..(ExpectedPhrase.Length * 2)];
		var expected = new byte [ExpectedPhrase.Length];
		for (var i = 0; i < ExpectedPhrase.Length; i++)
			expected [i] = (byte) (ExpectedPhrase [i] + 2);
		Assert.That (notes, Is.EqualTo (expected));
	}

	[Test]
	public void ThirdRepetitionIsTransposedUpTwoWholeSteps ()
	{
		var notes = DovregubbensHallMelody.Notes [(ExpectedPhrase.Length * 2)..(ExpectedPhrase.Length * 3)];
		var expected = new byte [ExpectedPhrase.Length];
		for (var i = 0; i < ExpectedPhrase.Length; i++)
			expected [i] = (byte) (ExpectedPhrase [i] + 4);
		Assert.That (notes, Is.EqualTo (expected));
	}

	[Test]
	public void AllNotesAreWithinValidMidiRange ()
	{
		foreach (var note in DovregubbensHallMelody.Notes)
			Assert.That (note, Is.InRange ((byte) 0, (byte) 127));
	}

	[Test]
	public void EachRepetitionIsFasterThanThePrevious ()
	{
		var phraseLength = ExpectedPhrase.Length;
		var firstRepetitionDuration = DovregubbensHallMelody.Durations [0];
		var secondRepetitionDuration = DovregubbensHallMelody.Durations [phraseLength];
		var thirdRepetitionDuration = DovregubbensHallMelody.Durations [phraseLength * 2];

		Assert.That (secondRepetitionDuration, Is.LessThan (firstRepetitionDuration));
		Assert.That (thirdRepetitionDuration, Is.LessThan (secondRepetitionDuration));
	}

	[Test]
	public void DurationsDecreaseSmoothlyAndContinuouslyAcrossTheWholeMelody ()
	{
		// The tempo should accelerate gradually note-by-note across the whole melody (a
		// continuous accelerando), not in abrupt jumps between repetitions. Every note's
		// duration should be less than or equal to the previous note's duration, except for
		// the very last note, which is intentionally held longer for a dramatic finish.
		var durations = DovregubbensHallMelody.Durations;
		for (var i = 1; i < durations.Length - 1; i++)
			Assert.That (durations [i], Is.LessThanOrEqualTo (durations [i - 1]),
				$"Duration should not increase at index {i}");
	}

	[Test]
	public void SpeedIncreaseAcrossTheWholeMelodyIsModerate ()
	{
		// The real piece speeds up noticeably but not extremely; guard against a future change
		// re-introducing an overly aggressive accelerando.
		var durations = DovregubbensHallMelody.Durations;
		var firstDuration = durations [0];
		var lastRegularNoteDuration = durations [^2]; // Excludes the held final note.
		var speedupRatio = (double) firstDuration / lastRegularNoteDuration;

		Assert.That (speedupRatio, Is.LessThanOrEqualTo (1.6));
	}

	[Test]
	public void FinalNoteIsHeldNoticeablyLongerThanThePrecedingNote ()
	{
		var durations = DovregubbensHallMelody.Durations;
		var finalNoteDuration = durations [^1];
		var secondToLastNoteDuration = durations [^2];

		// The final note is deliberately held ~3x longer than it otherwise would be, for a
		// dramatic finish. Allow some slack for the rounding involved in the linear
		// interpolation, rather than asserting an exact multiple.
		Assert.That (finalNoteDuration, Is.GreaterThanOrEqualTo (secondToLastNoteDuration * 2));
		Assert.That (finalNoteDuration, Is.LessThanOrEqualTo (secondToLastNoteDuration * 4));
	}
}
