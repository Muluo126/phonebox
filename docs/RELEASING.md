# Releasing PhoneBox

1. Update `agent/PhoneBox.Agent/PhoneBox.Agent.csproj`, Android `versionName` and its increasing `versionCode`.
2. Add dated release notes to `CHANGELOG.md`; update README and demo catalog counts when widgets/templates change.
3. Run `python tools/check-release.py`, `./gradlew lintDebug assembleDebug` in `android`, the agent tests, `npm test` in `tools/ui-tests`, and
   `pwsh tools/test-install-apk.ps1` on Windows. Build and verify the release-signed APK.
4. Commit the reviewed scope, push `main`, and wait for the build and Pages workflows to pass.
5. Manually run **Actions → release → Run workflow** on `main`. Leave **version** blank to use the source version;
   an explicit value must match it. Releases default to drafts for review. `scripts/release.ps1` derives the target
   repository from `origin` and supplies the source version. The helper defaults to a draft; use `-Publish` explicitly to publish.

For unattended releases after a reviewed merge, include `[auto-release]` in the main commit message and run
**build** for that commit. **publish after build** receives GitHub's successful completion event and dispatches
**release** with `draft=false`, using the source version and the existing macOS ARM64 omission preference.
It does not poll or wait. Only trusted push/manual builds of current main qualify; an advanced main or an existing
release is left alone. A failed build does not publish. The normal exact-commit release gate remains required.

Release requires the latest push-triggered or manually dispatched **build** run for the exact release commit SHA
to have completed successfully in this repository. It reads that run's result rather than invoking `build.yml`
again. A pull-request check (including its temporary merge commit), another commit's build, or another repository's
run cannot satisfy this gate. A newer queued, running, failed, cancelled or skipped build blocks release even if an
older run succeeded. The job prints the relevant workflow/run link and stops without waiting or starting builds.
Finish or fix the build first, then start a new release run. If a commit used `[skip ci]`, manually run **build**
on that commit before releasing. GitHub API failures also stop release; there is no bypass input.

Version, tag availability and the six required signing secrets are checked before the existing build result is
accepted. An existing tag is allowed only when
it resolves to the exact commit being built and has no draft or published release. A tag at another commit is never
moved: bump the source version (and Android versionCode) instead. In this fork, `v0.10.15` already points to an older
commit; publishing these changes requires a new version. Re-running an existing release never overwrites its assets.

The release workflow reuses the successful build result, then builds and smoke-runs the agent on native Windows x64/ARM64,
Linux x64/ARM64, and macOS ARM64/Intel runners (subject to the explicit macOS ARM64 omission below). It builds the signed APKs,
signs the macOS agent with PhoneBox's own certificate, creates
provenance attestations and SHA-256 checksums, and publishes the release notes from the changelog.
The reusable artifact contract also checks the real upload/download boundary with transfer fixtures: exact release
filenames and hashes, exclusion of debug intermediates, and the actual demo's Pages tar format. It never publishes
a release or deploys Pages. Changes to Pages deployment still need a successful Pages workflow on `main`.
Each macOS leg also builds `PhoneBox-<version>-<rid>.dmg`: the same signed agent in `PhoneBox.app` (`tools/make-macos-dmg.sh`), signed
with the same certificate and identifier, so its designated requirement equals the zip's. `tools/check-macos-dmg.sh` mounts the image,
verifies the signature, compares the two requirements and smoke-runs the agent from the app; `build.yml` runs the same steps with its
throwaway certificate on every change. The DMG is not notarized (that needs an Apple Developer ID), so a copy downloaded to another Mac
is blocked the first time and needs System Settings > Privacy & Security > Open Anyway (right-click > Open only works up to macOS 14).

The Windows x64 leg also builds `PhoneBox-<version>-win-x64-setup.exe` (Inno Setup, `packaging/windows/PhoneBox.iss`,
`tools/make-windows-installer.ps1`) around the same `PhoneBoxAgent.exe` the zip has, signed or not as the zip's is.
`tools/test-windows-installer.ps1` installs it silently on the runner, runs the installed agent through `smoke-agent.py`,
upgrades over it while the agent runs, checks the Startup shortcut follows the autostart task, and uninstalls it; `build.yml` runs
the same on every change. It installs into `%LOCALAPPDATA%\PhoneBox\app`, so the agent's self-update keeps working. The `AppId`
in the `.iss` must never change. Inno Setup is pinned in `tools/install-inno-setup.ps1`: bump it there and the next run tests it.
The installer file itself is not Authenticode-signed (SignPath signs `PhoneBoxAgent.exe`).

Only the upstream repository updates the Scoop bucket and generates winget manifests in a follow-up commit.
Fork releases skip that step, because upstream package identifiers and URLs must not carry hashes from fork binaries.
Winget manifests are prepared for submission; generation alone does not mean the package is accepted into winget-pkgs.

An agent running from `PhoneBox.app` updates itself from the release's DMG (`UpdateService.UpdateBundleAsync`): it downloads
`PhoneBox-<version>-<rid>.dmg`, checks it against `SHA256SUMS-<version>.txt`, copies the new app out of the image, verifies its signature,
swaps it for the running app (two renames in the same folder) and restarts. So a release must carry a DMG for every macOS `rid`, named
`PhoneBox-<version>-<rid>.dmg`, or apps on that `rid` see no update; a folder the user cannot write to (an admin-only /Applications)
makes the update fail with a message instead.

The agent zips are self-contained single files: each one carries its own .NET runtime, so .NET security fixes
reach users only through a PhoneBox release. When .NET ships a fix for Kestrel, TLS or the runtime, publish a patch
release (`setup-dotnet` with `10.0.x` picks up the newest runtime). Single-file bundles are not compressed on
purpose: the zip is barely smaller and a compressed bundle costs about 90 MB more memory in a process that runs all day.

Required GitHub Actions secrets are `PHONEBOX_KEYSTORE_BASE64`, `PHONEBOX_STORE_PASSWORD`, `PHONEBOX_KEY_ALIAS`
and `PHONEBOX_KEY_PASSWORD`. Keep the original Android signing key: an incompatible APK must fail the update
while preserving the installed app and its data. Never commit the key or its passwords.

The macOS agent is signed with a self-signed certificate made once with `tools/make-macos-signing-cert.sh`
(secrets `MACOS_SIGNING_P12_BASE64` and `MACOS_SIGNING_P12_PASSWORD`; the release stops without them). Every release
then has the same designated requirement, `identifier "net.oxog.phonebox.agent"` plus that certificate, so macOS keeps
the Accessibility permission across updates. Keep the certificate: a new one, a new identifier or the hardened runtime
(library validation would refuse the native libraries next to the agent) makes every Mac user grant it again. The
build workflow runs the same signing step with a throwaway certificate on every change.

`PhoneBoxAgent.exe` in the Windows zip is Authenticode-signed through [SignPath Foundation](https://signpath.org)
while the repository variable `SIGNPATH_SIGNING_POLICY` is `release-signing` (the API token is the
`SIGNPATH_API_TOKEN` secret). The release then waits, up to an hour, for the signing request to be approved in
SignPath; the signature is checked on Windows before the smoke test, and the zip, checksums, attestation and package
manifests all cover the signed file. Without the variable the agent is released unsigned. The **signing test**
workflow runs the same step on its own with the test certificate, without releasing anything.

After publishing, verify the tag points to the intended commit, every asset matches `SHA256SUMS-<version>.txt`,
and `gh attestation verify <asset> --repo ersinkoc/phonebox` succeeds for the APK and agent archives.
Extract downloaded archives and run `python tools/smoke-agent.py <executable> --version <version>` on available
native machines. Separate CI proof, downloaded-binary checks and physical-device tests in the release report.

`scripts/build.ps1` is a local packaging helper. `scripts/release.ps1` dispatches the gated GitHub release workflow.
This release process does not submit packages to external registries automatically.

## Upstream synchronization without a release

The fork source currently stays at 0.10.16 while incorporating upstream changes through 0.10.19.
Those changes are recorded under Unreleased; this does not replace the published 0.10.16 assets or move its tag.
Before publishing another fork build, select a new source version and increasing Android versionCode together.
The Scoop bucket and `ersinkoc.PhoneBox` WinGet manifests describe upstream releases: keep their upstream URLs
and upstream asset checksums together. Fork releases do not regenerate those manifests.

## Fork Android artifacts and updates

Routine macOS Agent and iOS Simulator CI use `macos-15-intel` because hosted ARM64 jobs repeatedly failed to
acquire runners. The Agent CI publishes and smoke-tests `osx-x64` natively. Release still uses native ARM64 and
Intel runners for their matching artifacts; an ARM64 runner capacity failure must be retried when capacity returns,
not treated as a successful ARM64 test.

Releases default to `skip_macos_arm64=true` in both the dispatch form and `scripts/release.ps1`, avoiding the
constrained hosted ARM64 queue. To include native Apple Silicon artifacts, uncheck that input or use
`scripts/release.ps1 -SkipMacosArm64:$false`. Skipping omits only the macOS ARM64 matrix entry and its ZIP/DMG,
adjusts the exact artifact counts, and adds a platform availability notice to the release notes. All remaining
checks, native smoke tests, signing, checksums and provenance remain required. Existing Apple Silicon native
installations do not receive an Intel replacement from the updater.

Both debug engines are built and uploaded separately as `phonebox-apk-system` and `phonebox-apk-embedded`.
Release APKs use the same configured signing key and have distinct filenames:

- `PhoneBox-<version>.apk`: system WebView, the default for desktop installs and automatic updates.
- `PhoneBox-<version>-gecko128-armv7.apk`: embedded legacy engine for 32-bit Android vendor phones.

Embedded builds require manual upgrades using the matching embedded APK. The agent skips USB replacement of a
`-gecko` build and refuses to serve the ordinary APK to it over Wi-Fi. Both APKs are covered by release checksums
and provenance. `contract-*` workflow artifacts are transfer-test fixtures and must never be installed.

New installs and new agent configurations use `Muluo126/phonebox` as their release source. Existing configurations
keep their explicit `updates.repo`: edit **Update repository** in Settings → Updates and save it as `Muluo126/phonebox` if it still names the upstream.
Android signature checks remain in place; upstream-signed apps cannot be replaced by a differently signed fork APK.
