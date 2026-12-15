# Security

## Supported versions

Only the latest release is supported. Fixes go into the next release, not into older versions.

## Reporting a problem

Report security problems privately. Please don't open a public issue.

Use **Report a vulnerability** on the Security tab of
[github.com/Slayumind/aiko](https://github.com/Slayumind/aiko/security). It opens a private
report that only the maintainer can see.

You'll get a first answer within seven days. If a fix is needed, the changelog of the release with
the fix mentions it and credits you, unless you ask not to be named.

## What matters most

The most sensitive thing Aiko touches is the Claude Code access token, used in direct mode. Reports
about the token, the Claude Code settings file or any address Aiko connects to matter most.
[PRIVACY.md](PRIVACY.md) describes how Aiko handles the token today.

## Checking what you downloaded

Every release comes with `SHA256SUMS.txt` and a build provenance attestation. The file covers both
systems, and every file in the release is attested.

```
sha256sum -c SHA256SUMS.txt
gh attestation verify Slayumind.Aiko-win-Setup.exe --repo Slayumind/aiko
```

The attestation shows that the GitHub Actions workflow in this repository built the file from the
commit named in the release.

### The macOS download

The disk image and the app inside it are signed with an Apple Developer ID and notarized by Apple.
Both checks work offline, because the notarization ticket is stapled to the file:

```
shasum -a 256 -c SHA256SUMS.txt
codesign --verify --deep --strict --verbose=2 /Applications/Aiko.app
spctl -a -vv -t install Aiko-<version>.dmg
gh attestation verify Aiko-<version>.dmg --repo Slayumind/aiko
```

`codesign` should say the app is valid on disk and that its requirements are satisfied, and `spctl`
should say `accepted` with `source=Notarized Developer ID`. If either says something else, don't
open the app and report it.

`shasum -a 256 -c` reports every file you didn't download as missing and ends with an error, so
compare the one line yourself if you only took the DMG:

```
shasum -a 256 Aiko-<version>.dmg
grep Aiko- SHA256SUMS.txt
```

## Update signatures

The release workflow signs `SHA256SUMS.txt` with an ECDSA P-256 key and adds the signature as
`SHA256SUMS.txt.sig`. The public key is `update-public-key.pem` in this repository, and Aiko ships
it. Aiko installs an update only when the signature is good and the downloaded file matches its
line in `SHA256SUMS.txt`; otherwise the file is thrown away, nothing is replaced and the log says
why. While the key in this repository is still a placeholder, Aiko installs nothing at all.
Releases made before the key existed have no signature. To check a signed release yourself:

```
openssl dgst -sha256 -verify update-public-key.pem -signature SHA256SUMS.txt.sig SHA256SUMS.txt
sha256sum -c SHA256SUMS.txt
```

### How an update is installed

Aiko downloads an update only when you press **install** with the new version number, over its own
connection. It may open `github.com`, `api.github.com` and GitHub's two file stores and nothing
else, and it checks every redirect against the same list before it follows it.

**On Windows** Velopack downloads the package, and Velopack puts the checked package in place on
restart.

**On macOS** Aiko downloads the zip of the release, unpacks it into a temporary folder with `ditto`
and swaps the app bundle with two renames. A file the app downloads itself is not marked with
quarantine, so the new version starts without a warning. The old bundle is deleted only after the
new one is in place; if the swap fails, the old one is put back.
