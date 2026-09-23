// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#nullable enable
#pragma warning disable APL0005 // MidiDevice.Create is experimental
#pragma warning disable CS0618 // Obsolete API usage for demonstration

using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using AVFoundation;
using CoreGraphics;
using CoreMidi;
using Foundation;
using AppKit;
using UniformTypeIdentifiers;

namespace CoreMidiSample;

/// <summary>
/// A sample app that demonstrates the CoreMIDI API surface.
/// It creates a window with buttons to exercise various CoreMIDI features:
/// - Enumerating MIDI devices, entities, and endpoints
/// - Creating virtual MIDI sources and destinations
/// - Sending and receiving MIDI data using both legacy (MidiPacket) and modern (MidiEventList) APIs
/// - Creating and iterating MidiEventList packets
/// - Working with MIDI 2.0 structs (Midi2DeviceManufacturer, Midi2DeviceRevisionLevel, MidiCIProfileId)
/// - Using the MidiBluetoothDriver
/// </summary>
public class AppDelegate : NSApplicationDelegate {
	NSWindow? window;
	NSTextView? logView;
	MidiClient? client;
	AVAudioEngine? audioEngine;
	AVAudioUnitSampler? sampler;
	AVAudioSequencer? sequencer;
	bool midiFileIsPlaying;
	bool honorMidiFileInstruments = true;
	public string [] LaunchArguments { get; set; } = [];

	// A representative subset of the 128 General MIDI melodic instruments available in the
	// gs_instruments.dls bank loaded by ApplyInstrument below. Program numbers match the GM 1
	// Sound Set (e.g. https://www.midi.org/specifications-old/item/gm-level-1-sound-set).
	static readonly (string Name, byte Program) [] Instruments = {
		("Acoustic Grand Piano", 0),
		("Harpsichord", 6),
		("Church Organ", 19),
		("Nylon Guitar", 24),
		("Violin", 40),
		("Cello", 42),
		("Trumpet", 56),
		("French Horn", 60),
		("Bassoon", 70),
		("Flute", 73),
	};
	byte selectedInstrumentProgram = Instruments [0].Program;
	byte? loadedInstrumentProgram;

	public override void DidFinishLaunching (NSNotification notification)
	{
		SetupMenu ();
		SetupWindow ();
		InitializeMidi ();

		if (LaunchArguments.Contains ("--play-dovregubbens-hall"))
			PlayDovregubbensHall ();
	}

	void SetupMenu ()
	{
		NSMenu mainMenu = NSApplication.SharedApplication.MainMenu = new NSMenu ("CoreMIDI Sample");
		mainMenu.AddItem ("Sub", new ObjCRuntime.Selector ("sub"), "S");
		var subMenu = new NSMenu ("Sub");
		var quit = new NSMenuItem ("Quit", (sender, e) => {
			Cleanup ();
			NSApplication.SharedApplication.Terminate (this);
		});
		quit.Enabled = true;
		quit.KeyEquivalent = "q";
		quit.KeyEquivalentModifierMask = NSEventModifierMask.CommandKeyMask;
		subMenu.AddItem (quit);
		mainMenu.AutoEnablesItems = false;
		mainMenu.SetSubmenu (subMenu, mainMenu.ItemAt (0)!);
	}

	void SetupWindow ()
	{
		window = new NSWindow (new CGRect (100, 100, 900, 900),
			NSWindowStyle.Titled | NSWindowStyle.Resizable | NSWindowStyle.Closable | NSWindowStyle.Miniaturizable,
			NSBackingStore.Buffered, true);
		window.Title = "CoreMIDI Sample";
		window.MinSize = new CGSize (680, 600);

		var contentView = window.ContentView!;
		var topControlY = (double) contentView.Bounds.Height - 40;
		var topControlAutoresizing = NSViewResizingMask.MinYMargin | NSViewResizingMask.MaxXMargin;

		// Instrument picker for "Play Dovregubbens Hall".
		var instrumentLabel = new NSTextField {
			Frame = new CGRect (320, topControlY, 90, 30),
			Editable = false,
			Selectable = false,
			Bordered = false,
			DrawsBackground = false,
			StringValue = "Instrument:",
			AutoresizingMask = topControlAutoresizing,
		};
		contentView.AddSubview (instrumentLabel);

		var instrumentPopup = new NSPopUpButton (new CGRect (410, topControlY, 250, 30), false) {
			AutoresizingMask = topControlAutoresizing,
		};
		foreach (var instrument in Instruments)
			instrumentPopup.AddItem (instrument.Name);
		instrumentPopup.SelectItem (0);
		instrumentPopup.Activated += (s, e) => {
			var instrument = Instruments [(int) instrumentPopup.IndexOfSelectedItem];
			selectedInstrumentProgram = instrument.Program;
			Log ($"Instrument changed to {instrument.Name} (GM program {instrument.Program}).");
			ApplyInstrument ();
		};
		contentView.AddSubview (instrumentPopup);

		// Create buttons
		var buttonY = topControlY - 35;
		var buttonHeight = 30.0;
		var buttonSpacing = 5.0;

		var honorInstrumentsCheckbox = new NSButton (new CGRect (320, buttonY, 260, buttonHeight)) {
			AutoresizingMask = topControlAutoresizing,
		};
		honorInstrumentsCheckbox.SetButtonType (NSButtonType.Switch);
		honorInstrumentsCheckbox.Title = "Use instruments from MIDI file";
		honorInstrumentsCheckbox.State = NSCellStateValue.On;
		honorInstrumentsCheckbox.Activated += (s, e) =>
			honorMidiFileInstruments = honorInstrumentsCheckbox.State == NSCellStateValue.On;
		contentView.AddSubview (honorInstrumentsCheckbox);

		AddButton (contentView, "Enumerate Devices", ref buttonY, buttonHeight, buttonSpacing, EnumerateDevices);
		AddButton (contentView, "Create Virtual Source & Destination", ref buttonY, buttonHeight, buttonSpacing, CreateVirtualEndpoints);
		AddButton (contentView, "Send MIDI (Legacy MidiPacket)", ref buttonY, buttonHeight, buttonSpacing, SendMidiLegacy);
		AddButton (contentView, "Send MIDI (MidiEventList/UMP)", ref buttonY, buttonHeight, buttonSpacing, SendMidiEventList);
		AddButton (contentView, "Decode UMP Messages (ForEachEvent)", ref buttonY, buttonHeight, buttonSpacing, UniversalMessageDecodeDemo);
		AddButton (contentView, "Receive-Block Callback Ports", ref buttonY, buttonHeight, buttonSpacing, ReceiveBlockPortsDemo);
		AddButton (contentView, "Play Dovregubbens Hall", ref buttonY, buttonHeight, buttonSpacing, PlayDovregubbensHall);
		AddButton (contentView, "Open & Play MIDI File...", ref buttonY, buttonHeight, buttonSpacing, OpenAndPlayMidiFile);
		AddButton (contentView, "MIDI 2.0 Structs Demo", ref buttonY, buttonHeight, buttonSpacing, Midi2StructsDemo);
		AddButton (contentView, "Sysex Send (Async)", ref buttonY, buttonHeight, buttonSpacing, SysexSendDemo);
		AddButton (contentView, "Endpoint RefCons Demo", ref buttonY, buttonHeight, buttonSpacing, RefConsDemo);
		AddButton (contentView, "Clear Log", ref buttonY, buttonHeight, buttonSpacing, ClearLog);

		// Fill the area below the controls with the log and let only this view resize.
		var scrollView = new NSScrollView (new CGRect (10, 10, contentView.Bounds.Width - 20, buttonY - 10));
		logView = new NSTextView (scrollView.ContentView.Bounds);
		logView.Editable = false;
		logView.Font = NSFont.MonospacedSystemFont (12, NSFontWeight.Regular)!;
		logView.AutoresizingMask = NSViewResizingMask.WidthSizable | NSViewResizingMask.HeightSizable;
		scrollView.DocumentView = logView;
		scrollView.HasVerticalScroller = true;
		scrollView.AutoresizingMask = NSViewResizingMask.WidthSizable | NSViewResizingMask.HeightSizable;
		contentView.AddSubview (scrollView);

		window.Center ();
		window.MakeKeyAndOrderFront (this);
	}

	void AddButton (NSView parent, string title, ref double y, double height, double spacing, Action action)
	{
		var button = new NSButton (new CGRect (10, y, 300, height));
		button.Title = title;
		button.BezelStyle = NSBezelStyle.Rounded;
		button.AutoresizingMask = NSViewResizingMask.MinYMargin | NSViewResizingMask.MaxXMargin;
		button.Activated += (s, e) => action ();
		parent.AddSubview (button);
		y -= height + spacing;
	}

	void Log (string message)
	{
		if (logView is null)
			return;

		var text = logView.Value ?? "";
		logView.Value = text + message + "\n";
		logView.ScrollRangeToVisible (new NSRange (logView.Value.Length, 0));
	}

	void ClearLog ()
	{
		if (logView is not null)
			logView.Value = "";
	}

	void InitializeMidi ()
	{
		client = new MidiClient ("CoreMidiSample");
		client.ObjectAdded += (s, e) => Log ($"MIDI object added: {e.Child}");
		client.ObjectRemoved += (s, e) => Log ($"MIDI object removed: {e.Child}");
		client.SetupChanged += (s, e) => Log ("MIDI setup changed");
		Log ("MIDI client initialized.");
		Log ($"Devices: {Midi.DeviceCount}, Sources: {Midi.SourceCount}, Destinations: {Midi.DestinationCount}");
	}

	bool EnsureAudioPlaybackReady ()
	{
		if (audioEngine is null || sampler is null || !audioEngine.Running) {
			sequencer?.Stop ();
			sequencer?.Dispose ();
			audioEngine?.Stop ();
			sampler?.Dispose ();
			audioEngine?.Dispose ();

			sequencer = null;
			audioEngine = new AVAudioEngine ();
			sampler = new AVAudioUnitSampler ();
			audioEngine.AttachNode (sampler);
			if (OperatingSystem.IsMacOSVersionAtLeast (27)) {
				if (!audioEngine.Connect (sampler, audioEngine.MainMixerNode, null, out var connectionError)) {
					Log ($"Failed to connect the sampler to the audio engine: {connectionError?.LocalizedDescription ?? "unknown error"}");
					return false;
				}
			} else {
				audioEngine.Connect (sampler, audioEngine.MainMixerNode, null);
			}
			audioEngine.Prepare ();

			if (!audioEngine.StartAndReturnError (out var error)) {
				Log ($"Failed to start audio engine: {error?.LocalizedDescription ?? "unknown error"}");
				return false;
			}

			// Force ApplyInstrument below to (re)load the sound bank on the freshly created sampler.
			loadedInstrumentProgram = null;
		}

		ApplyInstrument ();
		return true;
	}

	// AVAudioUnitSampler's built-in default instrument (used if no sound bank is loaded) is a
	// crude sine-ish synth, not a real instrument. Load macOS's bundled General MIDI DLS bank and
	// select the currently-chosen instrument's program from it. This is called both when the audio
	// engine is (re)started and whenever the instrument picker changes, so switching instruments
	// works even while nothing is playing yet.
	void ApplyInstrument ()
	{
		if (sampler is null)
			return;

		if (loadedInstrumentProgram == selectedInstrumentProgram)
			return;

		// This DLS bank contains the full General MIDI instrument set (128 melodic instruments,
		// program numbers 0-127, e.g. 6=Harpsichord, 19=Church Organ, 24=Nylon Guitar, 42=Cello,
		// 56=Trumpet, 71=Bassoon, 73=Flute) plus a percussion kit on channel 10 -- see the
		// Instruments array above for the subset exposed through the instrument picker.
		var gmBankUrl = NSUrl.FromFilename ("/System/Library/Components/CoreAudio.component/Contents/Resources/gs_instruments.dls");
		// kAUSampler_DefaultMelodicBankMSB (121) / kAUSampler_DefaultBankLSB (0): the standard bank
		// select values for General MIDI melodic instruments (see AudioUnit/AUComponent.h).
		if (sampler.LoadSoundBank (gmBankUrl, selectedInstrumentProgram, 121, 0, out var soundBankError)) {
			loadedInstrumentProgram = selectedInstrumentProgram;
			return;
		}

		Log ($"Failed to load the General MIDI sound bank: {soundBankError?.LocalizedDescription ?? "unknown error"}. Falling back to the default (non-piano) instrument.");
		sampler.SendProgramChange (selectedInstrumentProgram, 0);
		loadedInstrumentProgram = selectedInstrumentProgram;
	}

	async Task<bool> PlayMidiFileOnSpeakers (NSUrl midiFile, bool honorProgramChanges)
	{
		if (!EnsureAudioPlaybackReady () || audioEngine is null || sampler is null)
			return false;

		sequencer?.Stop ();
		sequencer?.Dispose ();

		var midiSequencer = new AVAudioSequencer (audioEngine);
		NSError? loadError;
		bool loaded;
		if (honorProgramChanges) {
			loaded = midiSequencer.Load (midiFile, AVMusicSequenceLoadOptions.PreserveTracks, out var nativeLoadError);
			loadError = nativeLoadError;
		} else {
			loaded = LoadWithoutProgramChanges (midiSequencer, midiFile, out loadError);
		}
		if (!loaded) {
			if (loadError is not null)
				Log ($"Could not load the MIDI file: {loadError.LocalizedDescription}");
			midiSequencer.Dispose ();
			return false;
		}

		foreach (var track in midiSequencer.Tracks)
			track.DestinationAudioUnit = sampler;

		ApplyInstrument ();
		midiSequencer.PrepareToPlay ();
		midiSequencer.CurrentPositionInSeconds = 0;
		sequencer = midiSequencer;

		if (!midiSequencer.Start (out var playbackError)) {
			Log ($"Could not start MIDI playback: {playbackError.LocalizedDescription}");
			return false;
		}

		while (midiSequencer.Playing)
			await Task.Delay (100);
		return true;
	}

	bool LoadWithoutProgramChanges (AVAudioSequencer midiSequencer, NSUrl midiFile, out NSError? loadError)
	{
		loadError = null;
		var path = midiFile.Path;
		if (path is null) {
			Log ("The selected MIDI file does not have a local path.");
			return false;
		}

		byte [] filteredMidi;
		try {
			filteredMidi = MidiFileProgramChangeFilter.RemoveProgramChanges (File.ReadAllBytes (path));
		} catch (IOException ex) {
			Log ($"Could not read the MIDI file: {ex.Message}");
			return false;
		} catch (UnauthorizedAccessException ex) {
			Log ($"Could not access the MIDI file: {ex.Message}");
			return false;
		} catch (InvalidDataException ex) {
			Log ($"Could not filter the MIDI file's instruments: {ex.Message}");
			return false;
		}

		using var data = NSData.FromArray (filteredMidi);
		var loaded = midiSequencer.Load (data, AVMusicSequenceLoadOptions.PreserveTracks, out var nativeLoadError);
		loadError = nativeLoadError;
		return loaded;
	}

	/// <summary>
	/// Demonstrates enumerating MIDI devices, entities, and endpoints.
	/// Uses: Midi.DeviceCount, Midi.GetDevice, MidiDevice.EntityCount, MidiDevice.GetEntity,
	///       MidiEntity.Sources, MidiEntity.Destinations, MidiEntity.GetSource, MidiEntity.GetDestination,
	///       MidiEndpoint.GetSource, MidiEndpoint.GetDestination, MidiEndpoint.EndpointName,
	///       Midi.ExternalDeviceCount, Midi.GetExternalDevice, MidiDevice.UniqueID.
	/// </summary>
	void EnumerateDevices ()
	{
		Log ("=== MIDI Device Enumeration ===");
		Log ($"Total devices: {Midi.DeviceCount}");
		Log ($"Total external devices: {Midi.ExternalDeviceCount}");
		Log ($"Total sources: {Midi.SourceCount}");
		Log ($"Total destinations: {Midi.DestinationCount}");
		Log ("");

		for (nint i = 0; i < Midi.DeviceCount; i++) {
			var device = Midi.GetDevice (i);
			if (device is null)
				continue;
			Log ($"Device {i}: UniqueID={device.UniqueID}");

			for (nint j = 0; j < device.EntityCount; j++) {
				var entity = device.GetEntity (j);
				if (entity is null)
					continue;
				Log ($"  Entity {j}: Sources={entity.Sources}, Destinations={entity.Destinations}");

				for (nint k = 0; k < entity.Sources; k++) {
					var src = entity.GetSource (k);
					Log ($"    Source {k}: {src?.EndpointName ?? "(unnamed)"}");
				}
				for (nint k = 0; k < entity.Destinations; k++) {
					var dst = entity.GetDestination (k);
					Log ($"    Destination {k}: {dst?.EndpointName ?? "(unnamed)"}");
				}
			}
		}

		// Enumerate external devices
		Log ("");
		for (nint i = 0; i < Midi.ExternalDeviceCount; i++) {
			var extDevice = Midi.GetExternalDevice (i);
			if (extDevice is null)
				continue;
			Log ($"External Device {i}: UniqueID={extDevice.UniqueID}");
		}

		// FindByUniqueId demo
		if (Midi.DeviceCount > 0) {
			var firstDevice = Midi.GetDevice (0);
			if (firstDevice is not null) {
				var uid = firstDevice.UniqueID;
				var findStatus = MidiObject.FindByUniqueId (uid, out var found);
				Log ($"\nFindByUniqueId({uid}): status={findStatus}, found={found is not null}");
			}
		}
	}

	/// <summary>
	/// Demonstrates creating virtual MIDI sources and destinations.
	/// Uses: MidiClient.CreateVirtualSource (legacy), MidiClient.CreateVirtualSource (Protocol),
	///       MidiClient.CreateVirtualDestination (legacy), MidiClient.CreateVirtualDestination (Protocol),
	///       MidiClient.CreateOutputPort, MidiClient.CreateInputPort, MidiPort.PortName.
	/// </summary>
	void CreateVirtualEndpoints ()
	{
		if (client is null)
			return;

		Log ("=== Virtual Endpoint Creation ===");

		// Legacy API (obsolete but still functional - shown for comparison)
#pragma warning disable CA1422 // Validate platform compatibility (intentionally using obsolete API for demo)
		var legacySource = client.CreateVirtualSource ("SampleLegacySource", out var legacyStatus);
		Log ($"Legacy CreateVirtualSource: status={legacyStatus}");
		legacySource?.Dispose ();

		var legacyDest = client.CreateVirtualDestination ("SampleLegacyDest", out var legacyDestStatus);
		Log ($"Legacy CreateVirtualDestination: status={legacyDestStatus}");
		legacyDest?.Dispose ();
#pragma warning restore CA1422

		// Modern Protocol-based API
		var source = client.CreateVirtualSource ("SampleSource", MidiProtocolId.Protocol_1_0, out var srcStatus);
		Log ($"CreateVirtualSource (Protocol 1.0): status={srcStatus}, name={source?.EndpointName}");

		var source20 = client.CreateVirtualSource ("SampleSource_2_0", MidiProtocolId.Protocol_2_0, out var src20Status);
		Log ($"CreateVirtualSource (Protocol 2.0): status={src20Status}, name={source20?.EndpointName}");

		// Modern Protocol-based API with a native read-block callback (new API):
		// invoked whenever another client sends data to this destination.
		using var dest = client.CreateVirtualDestination ("SampleDest_1_0", MidiProtocolId.Protocol_1_0, NoopDestinationReadBlock, out var dstStatus);
		Log ($"CreateVirtualDestination (Protocol 1.0, callback): status={dstStatus}, name={dest?.EndpointName}");

		// Create ports
		using var outputPort = client.CreateOutputPort ("SampleOutputPort");
		Log ($"CreateOutputPort: name={outputPort?.PortName}");

		using var inputPort = client.CreateInputPort ("SampleInputPort");
		Log ($"CreateInputPort: name={inputPort?.PortName}");

		// Get dictionary properties on the source
		if (source is not null) {
			var props = source.GetDictionaryProperties (false);
			if (props is not null)
				Log ($"Source properties count: {props.Count}");
		}

		// Flush output on the destination (MIDIFlushOutput cancels pending scheduled
		// output that was queued for a destination).
		if (dest is not null) {
			dest.FlushOutput ();
			Log ("FlushOutput called on destination.");
		}

		// Create external device
		var extDevice = Midi.CreateExternalDevice ("SampleExtDevice", "SampleMfg", "SampleModel", out var extStatus);
		Log ($"CreateExternalDevice: status={extStatus}");
		if (extDevice is not null) {
			var addStatus = MidiSetup.AddExternalDevice (extDevice);
			Log ($"AddExternalDevice: status={addStatus}");
			var removeStatus = MidiSetup.RemoveExternalDevice (extDevice);
			Log ($"RemoveExternalDevice: status={removeStatus}");
		}

		// MidiDevice.Create (requires driver context, will return paramErr in user-space)
		var device = MidiDevice.Create (null, "SampleDevice", "SampleMfg", "SampleModel", out var devStatus);
		Log ($"MidiDevice.Create (no driver): status={(int) devStatus} (expected -50 paramErr)");

		source?.Dispose ();
		source20?.Dispose ();
	}

	static void NoopDestinationReadBlock (IntPtr eventList, IntPtr srcConnRefCon)
	{
		// This sample doesn't need to inspect the data received here; see
		// ReceiveBlockPortsDemo for a callback that actually parses incoming events.
	}

	/// <summary>
	/// Demonstrates sending MIDI data using the legacy MidiPacket API.
	/// Uses: MidiPacket constructor, MidiClient.CreateVirtualSource, MidiClient.CreateOutputPort.
	/// </summary>
	void SendMidiLegacy ()
	{
		if (client is null)
			return;

		Log ("=== Legacy MIDI Send (MidiPacket) ===");

		// Create a Note On packet (channel 0, note 60, velocity 100)
		var noteOnData = new byte [] { 0x90, 60, 100 };
		using var noteOnPacket = new MidiPacket (0, noteOnData);
		Log ($"MidiPacket: TimeStamp={noteOnPacket.TimeStamp}, Length={noteOnPacket.Length}");
		Log ($"  Data: [{string.Join (", ", noteOnPacket.ByteArray?.Select (b => $"0x{b:X2}") ?? Array.Empty<string> ())}]");

		// Create a Note Off packet
		var noteOffData = new byte [] { 0x80, 60, 0 };
		using var noteOffPacket = new MidiPacket (1000, noteOffData);
		Log ($"MidiPacket: TimeStamp={noteOffPacket.TimeStamp}, Length={noteOffPacket.Length}");

		// MidiPacket with range
		var fullData = new byte [] { 0xFF, 0x90, 64, 80, 0xFF };
		using var rangePacket = new MidiPacket (2000, fullData, 1, 3);
		Log ($"MidiPacket (range): Length={rangePacket.Length}");

		// Demonstrate Dispose. MidiPacket.Dispose() does not free memory passed in via the
		// IntPtr constructor (it doesn't own that buffer), so the caller must free it.
		var unmanagedBuffer = Marshal.AllocHGlobal (3);
		try {
			var disposablePacket = new MidiPacket (0, (ushort) 3, unmanagedBuffer);
			Log ($"MidiPacket BytePointer before dispose: {disposablePacket.BytePointer != IntPtr.Zero}");
			disposablePacket.Dispose ();
			Log ($"MidiPacket BytePointer after dispose: {disposablePacket.BytePointer != IntPtr.Zero}");
		} finally {
			Marshal.FreeHGlobal (unmanagedBuffer);
		}
	}

	/// <summary>
	/// Demonstrates sending MIDI data using the modern MidiEventList/UMP API.
	/// Uses: MidiEventList constructor, MidiEventList.Add, MidiEventList.PacketCount,
	///       MidiEventList.Protocol, MidiEventList.Iterate, MidiEventPacket.Timestamp,
	///       MidiEventPacket.WordCount, MidiEventPacket.Words, MidiEventPacket indexer.
	/// </summary>
	void SendMidiEventList ()
	{
		if (client is null)
			return;

		Log ("=== MidiEventList / UMP API ===");

		// Create an event list with Protocol 1.0
		using var list10 = new MidiEventList (MidiProtocolId.Protocol_1_0);
		Log ($"MidiEventList (Protocol 1.0): Protocol={list10.Protocol}, PacketCount={list10.PacketCount}");

		// Create an event list with Protocol 2.0
		using var list20 = new MidiEventList (MidiProtocolId.Protocol_2_0, 2048);
		Log ($"MidiEventList (Protocol 2.0, 2048 bytes): Protocol={list20.Protocol}, PacketCount={list20.PacketCount}");

		// Add UMP Note On: Type 2 (MIDI 1.0 Channel Voice), Group 0, Note On ch0, C4, vel 100
		// Format: 0x2090NNVV
		uint noteOnWord = 0x2090_3C64; // Note C4 (60=0x3C), velocity 100 (0x64)
		var added = list10.Add (0, new uint [] { noteOnWord });
		Log ($"Add NoteOn UMP: success={added}, PacketCount={list10.PacketCount}");

		// Add UMP Note Off
		uint noteOffWord = 0x2080_3C00;
		list10.Add (1000, new uint [] { noteOffWord });
		Log ($"Add NoteOff UMP: PacketCount={list10.PacketCount}");

		// Add multi-word packet (MIDI 2.0 Note On: 2 words)
		uint [] midi2NoteOn = { 0x4090_3C00, 0xFFFF_0000 }; // Type 4, Note On, C4, max velocity (velocity is the high 16 bits of word 2)
		list20.Add (0, midi2NoteOn);
		Log ($"Add MIDI 2.0 NoteOn (2 words): PacketCount={list20.PacketCount}");

		// Iterate using IEnumerable
		Log ("\nIterating MidiEventList (Protocol 1.0) via IEnumerable:");
		foreach (var packet in list10) {
			Log ($"  Packet: Timestamp={packet.Timestamp}, WordCount={packet.WordCount}, Word[0]=0x{packet.Words [0]:X8}");
		}

		// Iterate using callback (zero-copy)
		Log ("\nIterating via Iterate callback (zero-copy):");
		list10.Iterate ((ref MidiEventPacket packet) => {
			Log ($"  Packet: Timestamp={packet.Timestamp}, WordCount={packet.WordCount}");
			for (uint w = 0; w < packet.WordCount; w++)
				Log ($"    Word[{w}] = 0x{packet [(int) w]:X8}");
		});

		// Demonstrate MidiEventPacket struct
		Log ("\nMidiEventPacket struct:");
		var evtPacket = new MidiEventPacket ();
		evtPacket.Timestamp = 12345;
		evtPacket.Words = new uint [] { 0x2090_3C64, 0x2080_3C00 };
		Log ($"  Timestamp={evtPacket.Timestamp}, WordCount={evtPacket.WordCount}");
		Log ($"  Word[0]=0x{evtPacket [0]:X8}, Word[1]=0x{evtPacket [1]:X8}");

		// Demonstrate Add returning false when buffer is full
		using var smallList = new MidiEventList (MidiProtocolId.Protocol_1_0); // minimum size
		int count = 0;
		while (smallList.Add ((ulong) count, new uint [] { 0x2090_3C64 }))
			count++;
		Log ($"\nSmall buffer: fit {count} packets before running out of space (PacketCount={smallList.PacketCount})");
	}

	/// <summary>
	/// Demonstrates parsing raw UMP words into a decoded <see cref="MidiUniversalMessage" /> struct.
	/// Uses: MidiEventList.ForEachEvent, MidiUniversalMessage.Type, .Group,
	///       MidiUniversalMessageChannelVoice1/.Note, MidiUniversalMessageChannelVoice2/.Note,
	///       MidiUniversalMessageSystem, MidiUniversalMessageUtility.
	/// </summary>
	void UniversalMessageDecodeDemo ()
	{
		Log ("=== Universal MIDI Message Decode (ForEachEvent) ===");

		using var list = new MidiEventList (MidiProtocolId.Protocol_2_0, 4096);

		// A JR Clock utility message (Type 0).
		list.Add (0, new uint [] { 0x0010_1234 });
		// A MIDI 1.0 Channel Voice Note On (Type 2): channel 0, note 60, velocity 100.
		list.Add (100, new uint [] { 0x2090_3C64 });
		// A MIDI 1.0 System Common message: MTC Quarter Frame (Type 1), data byte 0x00.
		list.Add (200, new uint [] { 0x10F1_0000 });
		// A MIDI 2.0 Channel Voice Note On (Type 4): channel 0, note 64, attribute type 0, velocity 0x8000, attribute 0.
		list.Add (300, new uint [] { 0x4090_4000, 0x8000_0000 });

		list.ForEachEvent ((timeStamp, message) => {
			switch (message.Type) {
			case MidiMessageType.Utility:
				Log ($"  [{timeStamp,4}] Utility: Status={message.Utility.Status}");
				break;
			case MidiMessageType.System:
				Log ($"  [{timeStamp,4}] System: Status={message.System.Status}");
				break;
			case MidiMessageType.ChannelVoice1:
				var cv1 = message.ChannelVoice1;
				Log ($"  [{timeStamp,4}] ChannelVoice1: Status={cv1.Status}, Channel={cv1.Channel}, Note={cv1.Note.Number}, Velocity={cv1.Note.Velocity}");
				break;
			case MidiMessageType.ChannelVoice2:
				var cv2 = message.ChannelVoice2;
				Log ($"  [{timeStamp,4}] ChannelVoice2: Status={cv2.Status}, Channel={cv2.Channel}, Note={cv2.Note.Number}, Velocity={cv2.Note.Velocity}");
				break;
			default:
				Log ($"  [{timeStamp,4}] {message.Type}: Group={message.Group}");
				break;
			}
		});
	}

	/// <summary>
	/// Demonstrates the receive-block-based ports (the 14.0+ API): virtual destinations and
	/// input ports created with a native Objective-C block callback (MidiReceiveBlock), instead
	/// of a C# event. Note this is different from the obsolete MIDIReadProc function-pointer API
	/// used by the legacy (non-protocol) CreateVirtualDestination/CreateInputPort overloads.
	/// Uses: MidiClient.CreateVirtualDestination (protocol + callback), MidiClient.CreateInputPort
	///       (protocol + callback), MidiPort.ConnectSource, MidiEventList.Send, MidiEventList.Receive.
	/// </summary>
	async void ReceiveBlockPortsDemo ()
	{
		if (client is null)
			return;

		Log ("=== Receive-Block Callback Ports ===");

		lock (callbackLogLock)
			callbackLog.Clear ();

		var dest = client.CreateVirtualDestination ("FPVirtualDest", MidiProtocolId.Protocol_1_0, DestinationReadBlock, out var destStatus);
		Log ($"CreateVirtualDestination (callback): status={destStatus}, name={dest?.EndpointName}");

		var inputPort = client.CreateInputPort ("FPInputPort", MidiProtocolId.Protocol_1_0, InputPortReadBlock, out var inputStatus);
		Log ($"CreateInputPort (callback): status={inputStatus}, name={inputPort?.PortName}");

		var source = client.CreateVirtualSource ("FPVirtualSource", MidiProtocolId.Protocol_1_0, out var srcStatus);
		Log ($"CreateVirtualSource (Protocol 1.0): status={srcStatus}, name={source?.EndpointName}");

		try {
			if (inputPort is not null && source is not null) {
				var connectStatus = inputPort.ConnectSource (source);
				Log ($"MidiPort.ConnectSource: status={connectStatus}");
			}

			if (dest is not null) {
				using var outputPort = client.CreateOutputPort ("FPOutputPort");
				using var sendList = new MidiEventList (MidiProtocolId.Protocol_1_0);
				sendList.Add (0, new uint [] { 0x2090_3C64 }); // Note On C4
				var sendStatus = (MidiError) sendList.Send (outputPort, dest);
				Log ($"MidiEventList.Send -> virtual destination: status={sendStatus}");
			}

			if (source is not null) {
				using var receiveList = new MidiEventList (MidiProtocolId.Protocol_1_0);
				receiveList.Add (0, new uint [] { 0x2091_4064 }); // Note On D4 on channel 1
				var receiveStatus = (MidiError) receiveList.Receive (source);
				Log ($"MidiEventList.Receive <- virtual source: status={receiveStatus}");
			}

			// Give CoreMIDI a moment to dispatch the callbacks asynchronously before we read them.
			await Task.Delay (250);

			lock (callbackLogLock) {
				foreach (var line in callbackLog)
					Log (line);
			}
		} finally {
			inputPort?.Dispose ();
			source?.Dispose ();
			dest?.Dispose ();
		}
	}

	static readonly object callbackLogLock = new ();
	static readonly System.Collections.Generic.List<string> callbackLog = new ();

	static void DestinationReadBlock (IntPtr eventList, IntPtr srcConnRefCon)
	{
		using var list = new MidiEventList (eventList);
		foreach (var packet in list) {
			lock (callbackLogLock)
				callbackLog.Add ($"  [DestinationReadBlock] Timestamp={packet.Timestamp}, WordCount={packet.WordCount}, Word[0]=0x{packet.Words [0]:X8}");
		}
	}

	static void InputPortReadBlock (IntPtr eventList, IntPtr srcConnRefCon)
	{
		using var list = new MidiEventList (eventList);
		foreach (var packet in list) {
			lock (callbackLogLock)
				callbackLog.Add ($"  [InputPortReadBlock] Timestamp={packet.Timestamp}, WordCount={packet.WordCount}, Word[0]=0x{packet.Words [0]:X8}");
		}
	}

	/// <summary>
	/// Plays the complete Dovregubbens Hall (In the Hall of the Mountain King) reference
	/// performance through an AVAudioUnitSampler.
	/// </summary>
	async void PlayDovregubbensHall ()
	{
		var midiFile = NSBundle.MainBundle.GetUrlForResource ("DovregubbensHall", "mid");
		if (midiFile is null) {
			Log ("Could not find the bundled Dovregubbens Hall MIDI file.");
			return;
		}

		if (midiFileIsPlaying) {
			Log ("A MIDI file is already playing.");
			return;
		}

		midiFileIsPlaying = true;
		try {
			Log ("=== Dovregubbens Hall / In the Hall of the Mountain King ===");
			Log ("Playing the complete two-hand MIDI performance through speakers...");
			if (await PlayMidiFileOnSpeakers (midiFile, false))
				Log ("Playback finished.");
		} finally {
			midiFileIsPlaying = false;
		}
	}

	async void OpenAndPlayMidiFile ()
	{
		if (midiFileIsPlaying) {
			Log ("A MIDI file is already playing.");
			return;
		}

		var openPanel = NSOpenPanel.OpenPanel;
		var midiType = UTType.CreateFromExtension ("mid");
		if (midiType is not null)
			openPanel.AllowedContentTypes = new UTType [] { midiType };
		openPanel.AllowsMultipleSelection = false;
		openPanel.CanChooseDirectories = false;
		openPanel.CanChooseFiles = true;

		if (openPanel.RunModal () != (nint) NSModalResponse.OK || openPanel.Urls.Length == 0)
			return;

		var midiFile = openPanel.Urls [0];
		midiFileIsPlaying = true;
		try {
			var instrumentMode = honorMidiFileInstruments
				? "using instruments from the file"
				: $"using the selected instrument (GM program {selectedInstrumentProgram})";
			Log ($"Playing {midiFile.LastPathComponent} {instrumentMode}...");
			if (await PlayMidiFileOnSpeakers (midiFile, honorMidiFileInstruments))
				Log ("Playback finished.");
		} finally {
			midiFileIsPlaying = false;
		}
	}

	/// <summary>
	/// Demonstrates the MIDI 2.0 struct types.
	/// Uses: Midi2DeviceManufacturer, Midi2DeviceRevisionLevel,
	///       MidiCIProfileId, MidiCIProfileIdStandard, MidiCIProfileIdManufacturerSpecific.
	/// </summary>
	void Midi2StructsDemo ()
	{
		Log ("=== MIDI 2.0 Structs ===");

		// Midi2DeviceManufacturer
		var mfg = new Midi2DeviceManufacturer ();
		mfg.SysExIdByte = new byte [] { 0x00, 0x21, 0x1C }; // Example: Ableton
		Log ($"Manufacturer SysEx ID: [{string.Join (", ", mfg.SysExIdByte.Select (b => $"0x{b:X2}"))}]");

		// Single-byte manufacturer (padded with zeroes)
		var yamaha = new Midi2DeviceManufacturer ();
		yamaha.SysExIdByte = new byte [] { 0x43, 0x00, 0x00 }; // Yamaha
		Log ($"Yamaha SysEx ID: [{string.Join (", ", yamaha.SysExIdByte.Select (b => $"0x{b:X2}"))}]");

		// Midi2DeviceRevisionLevel
		var rev = new Midi2DeviceRevisionLevel ();
		rev.RevisionLevel = new byte [] { 1, 0, 3, 7 };
		Log ($"Revision Level: [{string.Join (".", rev.RevisionLevel)}]");

		// MidiCIProfileId - Standard profile
		var profileId = new MidiCIProfileId ();
		var standard = new MidiCIProfileIdStandard {
			ProfileIdByte1 = 0x7E,
			ProfileBank = 0x01,
			ProfileNumber = 0x02,
			ProfileVersion = 0x01,
			ProfileLevel = 0x00
		};
		profileId.Standard = standard;
		var readBack = profileId.Standard;
		Log ($"Standard Profile: Bank={readBack.ProfileBank}, Number={readBack.ProfileNumber}, Version={readBack.ProfileVersion}");

		// MidiCIProfileId - Manufacturer-specific profile
		var mfgProfile = new MidiCIProfileIdManufacturerSpecific {
			SysExId1 = 0x00,
			SysExId2 = 0x21,
			SysExId3 = 0x1C,
			Info1 = 0x10,
			Info2 = 0x20
		};
		profileId.ManufacturerSpecific = mfgProfile;
		var readBackMfg = profileId.ManufacturerSpecific;
		Log ($"Manufacturer Profile: SysEx=[0x{readBackMfg.SysExId1:X2}, 0x{readBackMfg.SysExId2:X2}, 0x{readBackMfg.SysExId3:X2}], Info=[0x{readBackMfg.Info1:X2}, 0x{readBackMfg.Info2:X2}]");

		// MidiBluetoothDriver
		Log ("\nMidiBluetoothDriver:");
		Log ($"  ActivateAllConnections returns: {MidiBluetoothDriver.ActivateAllConnections ()}");

		// MidiError enum values
		Log ("\nMidiError values:");
		foreach (MidiError err in Enum.GetValues<MidiError> ())
			Log ($"  {err} = {(int) err}");

		// Midi.Restart
		Log ("\nRestarting MIDI subsystem...");
		Midi.Restart ();
		Log ("MIDI subsystem restarted.");
	}

	/// <summary>
	/// Demonstrates the asynchronous sysex-sending APIs and reading raw sysex bytes back out
	/// of a UMP SysEx7 packet.
	/// Uses: MidiEndpoint.SendSysexAsync, MidiEndpoint.SendSysexUmpAsync, MidiEndpoint.SendSysexUmp8Async,
	///       MidiEventPacket.GetSysexBytes.
	/// </summary>
	async void SysexSendDemo ()
	{
		if (client is null)
			return;

		Log ("=== Sysex Send (Async) ===");

		var dest = client.CreateVirtualDestination ("SysexDemoDest", MidiProtocolId.Protocol_1_0, NoopDestinationReadBlock, out var destStatus);
		Log ($"CreateVirtualDestination: status={destStatus}");
		if (dest is null)
			return;

		// SysEx8 (Type 5) is a MIDI 2.0 UMP message type, so it needs its own Protocol 2.0
		// destination -- reusing the Protocol 1.0 destination above wouldn't be a valid example.
		var dest20 = client.CreateVirtualDestination ("SysexDemoDest_2_0", MidiProtocolId.Protocol_2_0, NoopDestinationReadBlock, out var dest20Status);
		Log ($"CreateVirtualDestination (Protocol 2.0): status={dest20Status}");

		try {
			// A minimal, well-formed MIDI 1.0 sysex message: F0 <manufacturer id> F7.
			var sysexData = new byte [] { 0xF0, 0x7D, 0x01, 0x02, 0xF7 };
			var sysexStatus = await dest.SendSysexAsync (sysexData);
			Log ($"SendSysexAsync: status={sysexStatus}");

			// Cancel a sysex send midway through, to exercise the cancellation path. When
			// cancellation wins the race, the returned task completes as canceled rather
			// than with a MidiError, so awaiting it can throw OperationCanceledException.
			using var cts = new System.Threading.CancellationTokenSource ();
			var cancelTask = dest.SendSysexAsync (sysexData, cts.Token);
			cts.Cancel ();
			try {
				var cancelStatus = await cancelTask;
				Log ($"SendSysexAsync (cancelled): status={cancelStatus}");
			} catch (OperationCanceledException) {
				Log ("SendSysexAsync (cancelled): task was canceled, as expected.");
			}

			// UMP SysEx7 (Type 3, MIDI 1.0 sysex, no F0/F7 wrapper): a single "complete" packet
			// (status=0) with 3 payload bytes (0x7D, 0x01, 0x02).
			uint [] umpSysexWords = { 0x3003_7D01, 0x0200_0000 };
			var umpStatus = await dest.SendSysexUmpAsync (umpSysexWords);
			Log ($"SendSysexUmpAsync: status={umpStatus}");

			// UMP SysEx8 (Type 5): a single "complete" packet (status=0) with stream ID 0 and
			// 5 payload bytes (0x7D, 0x01, 0x02, 0x03, 0x04). NumBytes (6) counts the stream ID
			// byte plus the 5 data bytes; the stream ID itself (here 0) is not part of the
			// sysex payload -- it's only used to interleave multiple simultaneous SysEx8 streams.
			// Sent on the Protocol 2.0 destination.
			uint [] ump8SysexWords = { 0x5006_007D, 0x0102_0304, 0x0000_0000, 0x0000_0000 };
			if (dest20 is not null) {
				var ump8Status = await dest20.SendSysexUmp8Async (ump8SysexWords);
				Log ($"SendSysexUmp8Async: status={ump8Status}");
			}

			// GetSysexBytes extracts MIDI 1.0-style sysex bytes, so it expects a UMP SysEx7
			// (Type 3) packet rather than the Type 5 SysEx8 packet used above.
			using var list = new MidiEventList (MidiProtocolId.Protocol_2_0);
			list.Add (0, umpSysexWords);
			list.Iterate ((ref MidiEventPacket packet) => {
				var data = packet.GetSysexBytes (0, out var getStatus);
				Log ($"GetSysexBytes: status={getStatus}, length={data?.Length ?? 0}");
			});
		} finally {
			dest.Dispose ();
			dest20?.Dispose ();
		}
	}

	/// <summary>
	/// Demonstrates getting and setting the two "refcon" (reference constant) values CoreMIDI
	/// stores per-endpoint. These are primarily intended for use by MIDI drivers to associate
	/// their own internal state with an endpoint; setting them on an app-created virtual
	/// endpoint (as done here) may fail with MidiError.GeneralParamError (-50) on some systems.
	/// Uses: MidiEndpoint.GetRefCons, MidiEndpoint.SetRefCons.
	/// </summary>
	void RefConsDemo ()
	{
		if (client is null)
			return;

		Log ("=== Endpoint RefCons Demo ===");

		var source = client.CreateVirtualSource ("RefConsDemoSource", MidiProtocolId.Protocol_1_0, out var srcStatus);
		Log ($"CreateVirtualSource: status={srcStatus}");
		if (source is null)
			return;

		try {
			var getStatus = source.GetRefCons (out var ref1, out var ref2);
			Log ($"GetRefCons (initial): status={getStatus}, ref1={ref1}, ref2={ref2}");

			var newRef1 = unchecked((IntPtr) 0x1234);
			var newRef2 = unchecked((IntPtr) 0x5678);
			var setStatus = source.SetRefCons (newRef1, newRef2);
			// RefCons are driver-owned storage; user-space callers may get GeneralParamError (-50)
			// here for a non-driver-created endpoint, which is expected and not a failure of the API.
			Log ($"SetRefCons: status={setStatus} (GeneralParamError/-50 is expected outside a MIDI driver)");

			getStatus = source.GetRefCons (out ref1, out ref2);
			Log ($"GetRefCons (after set): status={getStatus}, ref1={ref1}, ref2={ref2}");
		} finally {
			source.Dispose ();
		}
	}

	void Cleanup ()
	{
		client?.Dispose ();
		client = null;
		sequencer?.Stop ();
		sequencer?.Dispose ();
		audioEngine?.Stop ();
		sampler?.Dispose ();
		audioEngine?.Dispose ();
		sequencer = null;
		sampler = null;
		audioEngine = null;
	}
}
