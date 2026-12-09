Cozy Pixel UI Kit v1.2
======================
1730 UI sprites + 72 animations in 6 color styles: wood, cream, slate, mint, berry and night.

WHAT'S NEW IN v1.2 (Options & Menu Update)
  - Labelled menu buttons: PLAY, CONTINUE, RESUME, OPTIONS, SETTINGS, CREDITS, BACK, QUIT
    in every style, normal / hover / pressed / disabled
  - OPTIONS buttons with a gear icon or a sliders icon
  - New 'options' (sliders) icon, plus its icon buttons in every style
  - Ready-made options menu window (music + sound sliders, fullscreen toggle, back button) in every style
  - Options button click animation (8 frames) in every style

WHAT'S NEW IN v1.1 (Animated UI & Inventory Update)
  - Inventory windows (4x4 and 6x4 slot grids) and an 8-slot hotbar in every style
  - Round minimap frame, coin/gem/star counters, notification badges (1-9, !, NEW), quest toast
  - 15 keyboard key prompts (E, F, Q, R, X, Z, 1-4, ESC, TAB, SPACE, ENTER, SHIFT) in every style
  - Heart health rows (full / half / empty combinations)
  - 8-frame ANIMATIONS: button + icon-button clicks, toggle switch, checkbox tick, loading spinner,
    typing bubble, badge bounce, quest toast slide-in (all 6 styles), HP/MP/stamina/XP/magic
    drain + refill, heart beat, icon hops, hand cursor click
  - Animations/<category>/ holds horizontal strips + GIFs; animations.json lists frame sizes (100 ms per frame)

Folders
  Sizes/16px  base pixel scale (1x)
  Sizes/32px  2x nearest-neighbor enlargement
  Sizes/48px  3x nearest-neighbor enlargement
  Sprites/<category>/  individual PNGs
  Sheets/              one sheet per category
  sprite_index.csv     every sprite with its size
  nine_slice.json      9-slice border sizes for stretchable frames and buttons

Categories
  frames        windows, titled windows, panels, item slots, text fields, tooltips,
                speech bubbles, name tags, ribbons
  buttons_text  stretchable buttons (normal/hover/pressed/disabled) and tabs
  buttons_icon  icon buttons in every style, normal/hover/pressed
  icons         standalone 16px-grid icons
  bars          bar frames and HP/MP/stamina/XP/magic fills
  controls      toggles, checkboxes, radio buttons, sliders, scrollbars
  cursors       arrow, hand, grab, target
  inventory     inventory grids and hotbars (new in v1.1)
  hud           minimap, counters, badges, toasts, heart rows (new in v1.1)
  key_prompts   keyboard prompts (new in v1.1)
  buttons_menu  labelled menu buttons incl. OPTIONS (new in v1.2)
  menus         ready-made options menu windows (new in v1.2)

Import tips
  Use point / nearest-neighbor filtering, no mipmaps, no lossy compression.
  For stretchable pieces, set the 9-slice borders from nine_slice.json.
