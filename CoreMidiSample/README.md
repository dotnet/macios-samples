# CoreMIDI Sample

This sample demonstrates the CoreMIDI framework bindings for .NET, including both legacy and modern (MIDI 2.0/UMP) APIs.

## Features Demonstrated

### Device Enumeration
- Enumerate all MIDI devices, entities, and endpoints
- List external devices
- Find objects by unique ID
- Get dictionary properties

### Virtual Endpoints
- Create virtual MIDI sources (legacy and protocol-based)
- Create virtual MIDI destinations (legacy and protocol-based)
- Create input and output ports
- External device management (create, add, remove)

### MIDI Data (Legacy)
- Create `MidiPacket` instances with raw byte data
- Packet construction with byte arrays and ranges

### MIDI Data (Modern / UMP)
- Create `MidiEventList` with Protocol 1.0 and 2.0
- Add Universal MIDI Packets (UMP) to event lists
- Iterate packets using `IEnumerable<MidiEventPacket>` and zero-copy `Iterate` callback
- Handle timestamp-based packet merging
- Work with `MidiEventPacket` structs

### Dovregubbens Hall Melody
- The complete "Dovregubbens Hall" ("In the Hall of the Mountain King", from Grieg's Peer Gynt) performance from the bundled, public-domain, LilyPond-generated MIDI file
- Preserves both piano hands, polyphony, note velocities, pedal controls, rests, and tempo changes for the full 145-second piece
- Uses `AVAudioSequencer` with the system General MIDI sound bank; program changes are removed at playback time so the instrument picker controls playback

The bundled `DovregubbensHall.mid` is an unmodified copy of
`Dans_l_antre_du_roi_de_la_montagne.mid`, downloaded from the
[Mutopia Project's Edvard Grieg collection](https://www.mutopiaproject.org/cgibin/make-table.cgi?Composer=GriegE).
The work and the MIDI file are in the public domain.

### MIDI File Playback
- Open and play Standard MIDI Files (`.mid` and `.midi`) with `NSOpenPanel`
- Choose whether to honor instruments embedded in the MIDI file or remove program-change events and use the instrument picker
- Preserve note timing, tempo changes, controllers, and track duration while correctly handling running-status events

### MIDI 2.0 Structs
- `Midi2DeviceManufacturer` - manufacturer SysEx IDs
- `Midi2DeviceRevisionLevel` - device revision levels
- `MidiCIProfileId` - standard and manufacturer-specific CI profiles
- `MidiBluetoothDriver` - Bluetooth MIDI connection management

### Universal MIDI Message Decode
- Decode UMP words with `MIDIEventListForEachEvent` / `MidiEventList.ForEachEvent`
- Inspect `MidiMessageType` and per-type status across Utility, Channel Voice 1/2, and System messages

### Callback-Based Ports (Receive Blocks)
- Create virtual destinations and input ports using the delegate-based `MidiReceiveBlock` callback API
- Receive and process incoming `MidiEventList` data asynchronously

### Sysex Send
- Send legacy sysex bytes with `SendSysexAsync`, including task cancellation
- Send UMP SysEx7 and SysEx8 messages with `SendSysexUmpAsync` / `SendSysexUmp8Async`
- Extract raw sysex bytes back out of a UMP packet with `MidiEventPacket.GetSysexBytes`

### RefCons
- Get/set native reference constants on endpoints with `GetRefCons` / `SetRefCons`

## Requirements

- macOS 15.0 or later
- .NET 11.0 (preview) with the macOS workload installed
- Requires the updated CoreMIDI bindings (MidiEventList, MidiDevice.Create, MidiSetup, etc.)
  that ship with .NET for iOS/macOS after the CoreMIDI update from
  [dotnet/macios#4452](https://github.com/dotnet/macios/issues/4452) and
  [dotnet/macios#12489](https://github.com/dotnet/macios/issues/12489).

## Building

```bash
cd macOS
dotnet build
dotnet run
```

To immediately play Dovregubbens Hall through the speakers on launch:

```bash
dotnet run -- --play-dovregubbens-hall
```
