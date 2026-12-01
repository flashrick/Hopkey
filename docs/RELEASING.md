# Releasing Hopkey

Release binaries are built from source by GitHub Actions ([release.yml](../.github/workflows/release.yml)), never on a
developer machine, so anyone can check that a release matches the tagged source. Once the SignPath project is set up,
the same workflow has the binaries code-signed.

## Steps

1. Bump `<Version>` in [Directory.Build.props](../Directory.Build.props) (the only place the version lives), commit,
   PR, merge to `main`.
2. Tag the merge commit and push the tag:
   ```powershell
   git tag v0.9.0 origin/main
   git push origin v0.9.0
   ```
3. The **Release** workflow checks that the tag matches `<Version>`, builds, runs the self-test (`--no-perf`), publishes
   and zips the build as `Hopkey-v0.9.0-win-x64.zip` (the exact name the built-in updater looks for).
   - With SignPath set up: the workflow waits until the signing request is **approved in SignPath** (manual, every
     release), then checks every Hopkey binary has a valid Authenticode signature before zipping.
4. The zip is attached to the GitHub release of the tag:
   - if you already created the release (e.g. `gh release create v0.9.0 --title ... --notes-file ...`), the zip is
     uploaded to it;
   - otherwise the workflow creates a **draft** release with generated notes. Edit the notes and publish it:
     `gh release edit v0.9.0 --notes-file notes.md --draft=false`.

   Clients only see a release once it is published and has the zip, so there is no window where the updater finds a
   release without its asset.

To rebuild an existing tag (e.g. after setting up signing), run the workflow by hand: Actions → Release → Run workflow,
with the tag. The zip on the release is replaced.

## SignPath setup (one-time)

Hopkey applies for free code signing from the [SignPath Foundation](https://signpath.org). After the project is
accepted:

1. In SignPath, create the project, connect GitHub as a trusted build system for `flashrick/Hopkey`, and create a
   signing policy (release signing, manual approval).
2. Paste [.signpath/artifact-configuration.xml](../.signpath/artifact-configuration.xml) as the project's artifact
   configuration.
3. In GitHub → Settings → Secrets and variables → Actions, add:
   - secret `SIGNPATH_API_TOKEN` — a SignPath CI user's API token, with submitter rights on the signing policy;
   - variables `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_SIGNING_POLICY_SLUG`,
     `SIGNPATH_ARTIFACT_CONFIGURATION_SLUG`.

   Signing switches on as soon as `SIGNPATH_ORGANIZATION_ID` is set; until then releases are built unsigned.
4. Check the action's inputs against SignPath's current docs
   (<https://about.signpath.io/documentation/build-system-integration#github-actions>) the first time it runs.

SignPath Foundation conditions that affect the project (from <https://signpath.org/terms>): every team member uses
MFA on GitHub and SignPath; every release is approved by hand; only Hopkey's own binaries are signed; the README keeps
its **Code signing policy** and **Privacy** sections; nothing changes system configuration without the user turning it
on (autostart, run as administrator and the logon task are all off by default and set from Settings).
