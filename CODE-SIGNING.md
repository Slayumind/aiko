# Code signing policy

The macOS build of Aiko is signed and notarized. The Windows build is not signed yet, so SmartScreen
warns you when you start the installer.

## What is signed

A release has only files built from this repository by its GitHub Actions workflow
([release.yml](.github/workflows/release.yml)), started by a version tag. Nothing built on a personal
computer gets into it.

- **macOS.** The app, the two small programs inside it and the disk image are signed with an Apple
  Developer ID and notarized by Apple, in the same workflow.
- **Windows.** The files of Aiko have no code signature. Third-party files that come with the app, such
  as the .NET runtime, keep the signature of their own authors.
- **Both.** Every release has a list of checksums, a signature of that list and a build attestation of
  GitHub. Aiko checks the list and its signature before it installs an update.

## Team

| Role | Members |
|---|---|
| Committers and reviewers | [Aleksandr Fomichenko](https://github.com/Slayumind) |
| Approvers | [Aleksandr Fomichenko](https://github.com/Slayumind) |

Every release is approved by hand. The approver checks that the tag stands on `main` and that the
release notes match the changes. Everyone on the team uses multi-factor authentication for GitHub.

## Privacy

Aiko sends nothing over the network unless you turn it on. Direct mode, update checks and anonymous
counting each have their own switch, and all three are off by default.
[PRIVACY.md](PRIVACY.md) lists what Aiko reads, what it sends, where it keeps things and how to turn
each part off.

## Changes to your system

Aiko changes things outside its own folders only after you agree, in the setup checklist or in
settings:

- one line and Aiko's plugins in a Claude Code `settings.json`, with a copy of the original;
- its command folder at the start of your user `PATH`;
- account-switching functions in your PowerShell profile, turned off because they hide Aiko's
  commands, with a copy of the profile;
- a value under `HKCU\...\Run`, if you want Aiko to start with Windows.

Removing Aiko puts all of this back.

## Checking a download

[SECURITY.md](SECURITY.md) shows how to check the checksums, the build attestation and the
signature of the macOS app.
