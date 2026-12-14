# SonaBar recording mascot asset specification

## Missing asset

The repository currently contains only `resources/SonaBar-Mascot.png` and its app icon.
That PNG has the closed-mouth smile. The open-mouth character shown in the supplied reference
is part of a dark comparison image and already contains a static waveform; it is not a clean,
transparent recording-state asset that can be animated safely.

## Required recording-state image

- **File:** `resources/SonaBar-Mascot-Recording.png`
- **Format:** RGBA PNG with transparency outside the character.
- **Canvas:** Match the existing mascot's 1254 × 1254 canvas and character alignment so the two
  states can cross-fade without the body jumping or changing scale.
- **Character:** The same glossy turquoise/blue character, silhouette, proportions, highlights,
  eyes, smile details, arms and lighting as `SonaBar-Mascot.png`.
- **Only intended change:** Replace the closed smile with a visibly open, softly rounded mouth.
  Keep the dark interior and subtle rim consistent with the supplied reference. Do not include
  waveform bars in the PNG; those must be drawn live by WPF.
- **Waveform safe area:** Center the open mouth on the existing smile anchor (approximately
  50.8% from the left and 59.3% from the top). At the source canvas size, target an opening around
  23–28% of the character width and 12–16% of its height, with enough dark interior for several
  small bars to remain visible when the mascot is displayed at overlay size.
- **Clip boundary:** Keep the inside edge of the mouth clearly defined so the WPF waveform can be
  clipped to a rounded mouth-shaped geometry and cannot overlap the face or eyes.

## Runtime behavior after the asset is supplied

The existing clean waveform remains the default. A persisted `Clean` / `Mascot` preference will
be added to Dictation settings. Clean keeps the current overlay unchanged. Mascot uses the existing
mascot while idle, switches to the supplied open-mouth image while listening/processing, draws the
microphone-driven waveform only inside the mouth, and returns to the closed-mouth idle image when
finished. Processing animation is independent of audio input. The current clean pill is 76 × 29
device-independent pixels and its waveform is 48 × 22; the mascot presentation should use a
separate, approximately 56 × 56 compact surface with a uniformly scaled 48 × 48 character, while
leaving Clean dimensions and placement untouched.

The existing audio route remains the sole source of levels:
`AudioCaptureService.Level → AppController.QueueLevel → RecordingOverlay.AddLevel → Waveform`.
No second capture path is required.
