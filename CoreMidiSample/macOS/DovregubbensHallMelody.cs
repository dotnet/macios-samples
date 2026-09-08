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
/// This transcription is derived directly from a public-domain MIDI performance of the piece
/// (a LilyPond-engraved edition), not invented by ear: it is the actual opening 8-beat statement
/// of the theme in its original key of B minor and its original low register (B1-F#2, the
/// bassoon/cello register the piece opens in), including the real rhythm (mostly eighth notes,
/// with the longer notes that end each 2-beat group). In the real piece the theme is repeated
/// multiple times, transposed up an octave and played gradually faster each time; this class
/// mirrors that structure with 3 repetitions (each transposed up an octave) and a single
/// continuous accelerando across the whole passage (rather than abrupt jumps in tempo between
/// repetitions).
/// </remarks>
public static class DovregubbensHallMelody {
	// The opening 8-beat statement of the theme, in B minor, as transcribed from the source MIDI
	// file (beats 4-12 of the "right:solo" track): B1 C#2 D2 E2 F#2 D2 F#2 | F2 C#2 F2 | E2 C2 E2
	// (B1=35, C#2=37, D2=38, E2=40, F#2=42, F2=41, C2=36).
	static readonly byte [] Phrase = { 35, 37, 38, 40, 42, 38, 42, 41, 37, 41, 40, 36, 40 };

	// The rhythm of each note above, in eighth-note units (1 = eighth note, 2 = quarter note),
	// matching the source transcription. The whole phrase is 16 eighth-note units (8 beats) long.
	static readonly int [] PhraseUnits = { 1, 1, 1, 1, 1, 1, 2, 1, 1, 2, 1, 1, 2 };

	// The theme is repeated 3 times, transposed up an octave each time, mirroring the real piece.
	const int Repetitions = 3;
	const int SemitonesPerRepetition = 12;

	// The real piece plays each repetition faster than the last; this demo approximates that with
	// a single continuous accelerando (rather than abrupt jumps in tempo between repetitions),
	// expressed as the duration of one eighth-note unit at the start and end of the passage.
	const ulong FirstUnitMilliseconds = 220;
	const ulong LastUnitMilliseconds = 90;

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
			// Linearly interpolate the eighth-note-unit duration across the whole melody, for a
			// smooth, continuous accelerando instead of abrupt jumps in tempo between repetitions.
			var t = (double) i / (totalNotes - 1);
			var unitMilliseconds = FirstUnitMilliseconds - (ulong) ((FirstUnitMilliseconds - LastUnitMilliseconds) * t);
			var units = PhraseUnits [i % PhraseUnits.Length];
			durations [i] = unitMilliseconds * (ulong) units;
		}
		// Hold the very last note for a dramatic finish.
		durations [totalNotes - 1] *= 3;
		return durations;
	}
}
