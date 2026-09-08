// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#nullable enable

using System.Collections.Generic;

namespace CoreMidiSample;

/// <summary>
/// The melody data for "Dovregubbens Hall" ("In the Hall of the Mountain King"), the famous
/// theme from Edvard Grieg's Peer Gynt Suite No. 1, Op. 46 (1875, public domain).
/// </summary>
/// <remarks>
/// This is a simplified, beginner-friendly transcription of the main theme, transposed to D
/// minor (D E F G A Bb instead of the original B minor). In the real piece the theme is
/// repeated multiple times, transposed up a whole step and played faster and louder each time;
/// this class mirrors that structure with 3 repetitions.
/// </remarks>
public static class DovregubbensHallMelody {
	// One statement of the main theme, in D minor:
	// D E F D | D E F D | D E F G | F E D
	// (D4=62, E4=64, F4=65, G4=67)
	static readonly byte [] Phrase = { 62, 64, 65, 62, 62, 64, 65, 62, 62, 64, 65, 67, 65, 64, 62 };

	// The theme is repeated 3 times, transposed up a whole step (2 semitones) each time.
	const int Repetitions = 3;
	const int SemitonesPerRepetition = 2;

	// Each repetition is played faster than the last one (accelerando), like the real piece.
	static readonly ulong [] MillisecondsPerNoteByRepetition = { 220, 170, 130 };

	/// <summary>The MIDI note numbers for the melody, in order.</summary>
	public static byte [] Notes { get; } = BuildNotes ();

	/// <summary>The duration (in milliseconds) of each corresponding note in <see cref="Notes" />.</summary>
	public static ulong [] Durations { get; } = BuildDurations ();

	static byte [] BuildNotes ()
	{
		var notes = new List<byte> (Phrase.Length * Repetitions);
		for (var repetition = 0; repetition < Repetitions; repetition++) {
			var shift = repetition * SemitonesPerRepetition;
			foreach (var note in Phrase)
				notes.Add ((byte) (note + shift));
		}
		return notes.ToArray ();
	}

	static ulong [] BuildDurations ()
	{
		var durations = new List<ulong> (Phrase.Length * Repetitions);
		for (var repetition = 0; repetition < Repetitions; repetition++) {
			var duration = MillisecondsPerNoteByRepetition [repetition];
			for (var i = 0; i < Phrase.Length; i++)
				durations.Add (duration);
		}
		// Hold the very last note for a dramatic finish.
		durations [durations.Count - 1] *= 3;
		return durations.ToArray ();
	}
}
