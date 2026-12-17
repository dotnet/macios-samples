// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#nullable enable

using System;
using System.Buffers.Binary;
using System.IO;

namespace CoreMidiSample;

static class MidiFileProgramChangeFilter {
	static ReadOnlySpan<byte> HeaderChunk => "MThd"u8;
	static ReadOnlySpan<byte> TrackChunk => "MTrk"u8;

	public static byte [] RemoveProgramChanges (byte [] midiFile)
	{
		ArgumentNullException.ThrowIfNull (midiFile);

		var input = midiFile.AsSpan ();
		if (input.Length < 14 || !input [..4].SequenceEqual (HeaderChunk))
			throw new InvalidDataException ("The file does not contain a valid MIDI header.");

		var headerLength = ReadChunkLength (input, 4);
		var headerEnd = checked (8 + headerLength);
		if (headerLength < 6 || headerEnd > input.Length)
			throw new InvalidDataException ("The MIDI header is truncated.");

		using var output = new MemoryStream (input.Length);
		output.Write (input [..headerEnd]);

		var position = headerEnd;
		while (position < input.Length) {
			if (input.Length - position < 8)
				throw new InvalidDataException ("The MIDI file contains a truncated chunk header.");

			var chunkType = input.Slice (position, 4);
			var chunkLength = ReadChunkLength (input, position + 4);
			var chunkEnd = checked (position + 8 + chunkLength);
			if (chunkEnd > input.Length)
				throw new InvalidDataException ("The MIDI file contains a truncated chunk.");

			if (chunkType.SequenceEqual (TrackChunk)) {
				var filteredTrack = FilterTrack (input.Slice (position + 8, chunkLength));
				output.Write (TrackChunk);
				WriteUInt32 (output, (uint) filteredTrack.Length);
				output.Write (filteredTrack);
			} else {
				output.Write (input [position..chunkEnd]);
			}

			position = chunkEnd;
		}

		return output.ToArray ();
	}

	static byte [] FilterTrack (ReadOnlySpan<byte> track)
	{
		using var output = new MemoryStream (track.Length);
		var position = 0;
		byte runningStatus = 0;
		uint pendingDelta = 0;

		while (position < track.Length) {
			var delta = ReadVariableLengthQuantity (track, ref position);
			pendingDelta = checked (pendingDelta + delta);

			if (position >= track.Length)
				throw new InvalidDataException ("The MIDI track ends before an event.");

			var eventStart = position;
			var firstByte = track [position];
			byte status;
			if ((firstByte & 0x80) != 0) {
				status = firstByte;
				position++;
				if (status < 0xf0)
					runningStatus = status;
			} else {
				if (runningStatus == 0)
					throw new InvalidDataException ("The MIDI track uses running status before declaring a status byte.");
				status = runningStatus;
			}

			if (status == 0xff) {
				RequireBytes (track, position, 1);
				position++;
				var length = ReadVariableLengthQuantity (track, ref position);
				RequireBytes (track, position, length);
				position += checked ((int) length);
			} else if (status is 0xf0 or 0xf7) {
				var length = ReadVariableLengthQuantity (track, ref position);
				RequireBytes (track, position, length);
				position += checked ((int) length);
			} else if (status < 0xf0) {
				var dataLength = (status & 0xf0) is 0xc0 or 0xd0 ? 1 : 2;
				RequireBytes (track, position, (uint) dataLength);
				position += dataLength;
			} else {
				throw new InvalidDataException ($"Unsupported MIDI status byte 0x{status:X2}.");
			}

			if ((status & 0xf0) == 0xc0)
				continue;

			WriteVariableLengthQuantity (output, pendingDelta);
			pendingDelta = 0;

			if (status < 0xf0) {
				output.WriteByte (status);
				var dataStart = (firstByte & 0x80) != 0 ? eventStart + 1 : eventStart;
				output.Write (track [dataStart..position]);
			} else {
				output.Write (track [eventStart..position]);
			}
		}

		if (pendingDelta != 0)
			throw new InvalidDataException ("The MIDI track ends with a program change and no end-of-track event.");

		return output.ToArray ();
	}

	static int ReadChunkLength (ReadOnlySpan<byte> data, int position)
	{
		RequireBytes (data, position, 4);
		var length = BinaryPrimitives.ReadUInt32BigEndian (data.Slice (position, 4));
		if (length > int.MaxValue)
			throw new InvalidDataException ("The MIDI chunk is too large.");
		return (int) length;
	}

	static uint ReadVariableLengthQuantity (ReadOnlySpan<byte> data, ref int position)
	{
		uint value = 0;
		for (var i = 0; i < 4; i++) {
			RequireBytes (data, position, 1);
			var current = data [position++];
			value = (value << 7) | (uint) (current & 0x7f);
			if ((current & 0x80) == 0)
				return value;
		}
		throw new InvalidDataException ("The MIDI file contains an invalid variable-length quantity.");
	}

	static void WriteVariableLengthQuantity (Stream output, uint value)
	{
		Span<byte> bytes = stackalloc byte [4];
		var index = bytes.Length - 1;
		bytes [index] = (byte) (value & 0x7f);
		while ((value >>= 7) != 0)
			bytes [--index] = (byte) ((value & 0x7f) | 0x80);
		output.Write (bytes [index..]);
	}

	static void WriteUInt32 (Stream output, uint value)
	{
		Span<byte> bytes = stackalloc byte [4];
		BinaryPrimitives.WriteUInt32BigEndian (bytes, value);
		output.Write (bytes);
	}

	static void RequireBytes (ReadOnlySpan<byte> data, int position, uint count)
	{
		if (position < 0 || count > int.MaxValue || position > data.Length - (int) count)
			throw new InvalidDataException ("The MIDI file is truncated.");
	}
}
