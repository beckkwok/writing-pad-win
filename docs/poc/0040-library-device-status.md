# POC 0040: Library device status placement

Status: Implemented (POC)  
Date: 2026-12-11  
Related: issues #54, #79, #92

## Implemented

- Removed the device connection/battery readout from the Library notebook pane footer.
- Removed the Slate device label/address from the pane footer; the address field remains hidden for Sync compatibility.
- Kept the local reload action in the pane footer.
- Added a compact device status area to the Library main header:
  - grey/green connection light
  - short Connected / Not connected label
  - battery outline with proportional fill level and percentage
  - green/amber/red fill based on level
- Hid the global application footer while the Library page is active.
- Battery remains optional; when no reading is available the battery icon is outlined and the text is `--`.

## Not included

- Battery charging glyph.
- Status placement on other pages; those remain on the global footer until their redesign.
- Removing the global footer entirely.

## Verification

- WinUI x64 build succeeds.
- Runtime check: Library shows only main-panel device status; global footer is hidden.
