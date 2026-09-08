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
/// minor (D E F G A Bb instead of the original B minor) and placed in the low register the
/// bassoons/cellos play it in at the start of the piece. In the real piece the theme is repeated
/// multiple times, transposed up a whole step and played gradually faster and louder each time;
/// this class mirrors that structure with 3 repetitions and a single continuous accelerando
/// (rather than abrupt jumps in tempo between repetitions).
/// </remarks>
public static class DovregubbensHallMelody {
	// One statement of the main theme, in D minor:
	// D E F D | D E F D | D E F G | F E D
	// (D3=50, E3=52, F3=53, G3=55)
	static readonly byte [] Phrase = { 50, 52, 53, 50, 50, 52, 53, 50, 50, 52, 53, 55, 53, 52, 50 };

	// The theme is repeated 3 times, transposed up a whole step (2 semitones) each time.
	const int Repetitions = 3;
	const int SemitonesPerRepetition = 2;

	// The real piece accelerates gradually over the whole passage, not in sudden jumps between
	// repetitions, and the tempo only increases moderately (roughly 1.5x from start to finish).
	const ulong FirstNoteMilliseconds = 260;
	const ulong LastNoteMilliseconds = 170;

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
		var totalNotes = Phrase.Length * Repetitions;
		var durations = new ulong [totalNotes];
		for (var i = 0; i < totalNotes; i++) {
			// Linearly interpolate the note duration across the whole melody, for a smooth,
			// continuous accelerando instead of abrupt jumps in tempo between repetitions.
			var t = (double) i / (totalNotes - 1);
			durations [i] = FirstNoteMilliseconds - (ulong) ((FirstNoteMilliseconds - LastNoteMilliseconds) * t);
		}
		// Hold the very last note for a dramatic finish.
		durations [totalNotes - 1] *= 3;
		return durations;
	}
}
