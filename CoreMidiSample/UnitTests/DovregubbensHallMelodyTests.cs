// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using CoreMidiSample;
using NUnit.Framework;

namespace CoreMidiSample.UnitTests;

[TestFixture]
public class DovregubbensHallMelodyTests {
	// D E F D | D E F D | D E F G | F E D, starting at D4=62.
	static readonly byte [] ExpectedPhrase = { 62, 64, 65, 62, 62, 64, 65, 62, 62, 64, 65, 67, 65, 64, 62 };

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
	public void DurationIsConstantWithinARepetitionExceptForTheFinalNote ()
	{
		var phraseLength = ExpectedPhrase.Length;
		for (var repetition = 0; repetition < 3; repetition++) {
			var start = repetition * phraseLength;
			var expectedDuration = DovregubbensHallMelody.Durations [start];
			// The very last note of the whole melody is held longer; every other note in
			// every repetition should share the same duration as the first note in that
			// repetition.
			var end = start + phraseLength;
			var isLastRepetition = repetition == 2;
			var countToCheck = isLastRepetition ? phraseLength - 1 : phraseLength;
			for (var i = 0; i < countToCheck; i++)
				Assert.That (DovregubbensHallMelody.Durations [start + i], Is.EqualTo (expectedDuration),
					$"Duration mismatch at index {start + i}");
		}
	}

	[Test]
	public void FinalNoteIsHeldThreeTimesLongerThanItsRepetitionsBaseDuration ()
	{
		var phraseLength = ExpectedPhrase.Length;
		var thirdRepetitionBaseDuration = DovregubbensHallMelody.Durations [phraseLength * 2];
		var finalNoteDuration = DovregubbensHallMelody.Durations [^1];
		Assert.That (finalNoteDuration, Is.EqualTo (thirdRepetitionBaseDuration * 3));
	}
}
