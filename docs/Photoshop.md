# Photoshop on Windows

1. In Photoshop, enable **Use Graphics Processor** in Performance preferences
   and **Animated Zoom** in Tools preferences. Select Zoom (Z) and check
   **Scrubby Zoom** in the options bar. Return to your usual tool.
2. In Bridge, open **Applications → Photoshop → Load Photoshop defaults** and
   click **Save Photoshop profile**. This replaces any custom Photoshop assignments.
   To keep custom settings, manually assign the first three outputs below
   and turn off Tz inversion if upgrading from Preview 10.
3. Place the pointer over the image, away from panels or text fields.
   Try a test document first. The preset simulates left drags and depends
   on Photoshop accepting its temporary tool shortcuts.

| Motion | Output | Gesture |
| --- | --- | --- |
| Lift / press (Ty) | Photoshop scrub zoom | Ctrl+Space and horizontal drag |
| Left / right (Tx) | Photoshop pan X | Space and horizontal drag |
| Forward / back (Tz) | Photoshop pan Y | Space and vertical drag |
| Twist (Ry, Roll) | Brush size | Bracket keys |
| Pitch, Rz (Yaw), buttons and chord | Disabled | |

To try wheel zoom, assign **Zoom (Ctrl + wheel)** to Ty. Bridge sends small
wheel deltas. Photoshop decides how to interpret them and may step or scroll.
Scrubby Zoom is the default for continuous magnification.

The pointer returns to its starting point after a drag. If it reaches a screen
edge, center the cap and start again. If the image fits the window, zoom in
or enable **Overscroll**. Dominant axis and dominant plane allow diagonal
panning and reduce accidental zoom and brush changes. Adjust sensitivity for
speed and invert any reversed axis. The brush shortcuts assume US keys.

## Physical checks

- Zoom in, pan diagonally and reverse direction. Hold each zoom direction,
  then release and check that Ctrl is up. Select a brush and twist both ways.
- Switch away while deflected. Verify the other application's settings return.
- Save a large layered PSD in the foreground. The C628 fast blink follows
  English **Saving** progress with a percentage in the Windows title. The
  previous lighting mode resumes when the indicator disappears or you switch
  apps. An existing LED alert can delay the change. The title is read locally
  and never logged. Quick saves, localized titles and progress shown only in
  a document tab or status bar may produce no blink. The LED cannot confirm
  save success. Clear the blink checkbox and save to disable monitoring.
