# Third party notices

Aiko includes work by other people. Their licences are below.

## Geist and Geist Mono

Typefaces by Vercel, used for all text and numbers in the app. The font files are built into the
program, because a tray app has no browser to load them from a website.

- Licence: SIL Open Font License 1.1
- Source: https://github.com/vercel/geist-font
- The full licence text ships with the fonts: `src/Aiko.App/Assets/Fonts/OFL.txt`

## Oswald

A typeface by the Oswald Project Authors, used for the heads of screens. The app carries one static
file of weight 600, built into the program like Geist.

- Licence: SIL Open Font License 1.1
- Source: https://github.com/googlefonts/OswaldFont
- The full licence text ships with the font: `src/Aiko.App/Assets/Fonts/Oswald-OFL.txt`

## Uicons by Flaticon

Icons in the window: the marks of states, the buttons and the Office. Aiko draws them from their
vector paths, which are written in the source code.

- Licence: Flaticon License, free use with credit. These icons are not under Apache-2.0. To use
  them in your own work, take them from Flaticon under its terms.
- Credit: "Uicons by Flaticon", shown in the app under the version in the settings
- Source: https://www.flaticon.com/uicons
- The icon files are in `assets/icons`, and the licence text ships with the app:
  `src/Aiko.App/Assets/Licenses/uicons-LICENSE.txt`

## Microsoft.Windows.CsWin32

Generates the Windows API calls Aiko needs for the tray icon, the screens and the mouse. It's a
build-time tool, and none of it ends up in the program.

- Licence: MIT
- Source: https://github.com/microsoft/CsWin32

## Windows Terminal control and ConPTY

The terminal in the Aiko window. The control (`Microsoft.Terminal.Wpf`, `Microsoft.Terminal.Control.dll`)
draws the screen of the program, and ConPTY (`conpty.dll`, `OpenConsole.exe`) runs the program in a
pseudo console. Both come from the Windows Terminal project.

- Licence: MIT, Copyright (c) Microsoft Corporation
- Source: https://github.com/microsoft/terminal
- The licence text ships next to the app: `src/Aiko.App/Assets/Licenses/windows-terminal-LICENSE.txt`

## Velopack

Builds the installer and handles updates.

- Licence: MIT
- Source: https://github.com/velopack/velopack

## whisper.cpp

Turns speech into text for voice input, on the computer, for people who choose it in the settings. Aiko
ships its libraries (`whisper.dll`, `ggml*.dll`, and `whisper.framework` on macOS) from release b5454
(version 1.9.5). The speech model is not shipped: it is downloaded when the person chooses Whisper.

- Licence: MIT, Copyright (c) 2023-2026 The ggml authors
- Source: https://github.com/ggml-org/whisper.cpp
- The full licence texts of both ship in the `whisper` folder of the app:
  `src/Aiko.App/Assets/Licenses/`

## tinyasr

Turns speech into text for voice input, on the computer. Aiko ships a small library around it
(`aiko_tinyasr.dll`, and `libaiko_tinyasr.dylib` on macOS), built from its sources at commit
`c2e03f26442ab2e4b9e14c3919a85eede2f86d84` by `tools/build-tinyasr.ps1` and `tools/build-tinyasr-mac.sh`;
the code of Aiko's part is in `native/tinyasr`. The sources of tinyasr are not changed. The speech model
for English, Russian and Ukrainian (`tinyasr-en-ru-uk.tzf`) ships inside Aiko. It is the file of the same
commit, unpacked.

- Licence: Apache License 2.0
- Source: https://github.com/dkaraush/tinyasr
- The speech model was trained mostly on YODAS v3 (ESPnet), https://huggingface.co/datasets/espnet/yodas3,
  licence CC BY 3.0
- The full licence text ships as `tinyasr/tinyasr-LICENSE.txt`, on macOS in `Contents/Resources`

## Silero VAD

Tells speech from silence before whisper.cpp or tinyasr reads the sound. Aiko ships the model in two
formats: ggml for whisper.cpp (`ggml-silero-v5.1.2.bin`) and ONNX for tinyasr (`silero_vad.onnx`, from
the sources of tinyasr).

- Licence: MIT, Copyright (c) 2020-present Silero Team
- Source: https://github.com/snakers4/silero-vad, converted to ggml by https://huggingface.co/ggml-org/whisper-vad

## frontend-design and unslop (in the interface skill)

The `interface` skill retells and extends ideas from two skills: Anthropic's `frontend-design`
(how to choose a direction and avoid template defaults) and Damir Sokolovsky's `unslop` (the signs
of AI-looking interfaces, the order of the passes and the starting values). The text is written anew;
no files are copied. The starting values in `references/tokens.md` are adapted from unslop.

- frontend-design: Licence Apache-2.0, Copyright (c) Anthropic PBC.
  Source: https://github.com/anthropics/claude-plugins-official
- unslop: Licence CC BY 4.0, by Damir Sokolovsky (@heydamir). Source: https://github.com/heydamir/unslop

## Not included

Aiko is inspired by [notchi](https://github.com/sk-ruban/notchi), which is under GPL-3.0. Aiko
contains no code and no assets from notchi.

Aiko is not affiliated with Anthropic. "Claude" and "Anthropic" are trademarks of Anthropic PBC.
