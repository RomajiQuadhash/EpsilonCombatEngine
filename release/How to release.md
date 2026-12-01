# How to release

A release is a zip of TestMachine that someone can download from GitHub and play without installing .NET. `release.ps1`, next to this file, makes one. It can be run from any folder: it works from the repository's root whatever folder it is started in.

## Once, on a new machine

Install the GitHub CLI, which the script uses to make the release:

```
winget install GitHub.cli
```

Sign in:

```
gh auth login
```

Open a new terminal afterwards. One that was open before the install doesn't have `gh` on its PATH yet.

## Each release

1. Commit everything and push the branch. The release is tagged on GitHub's copy of the commit, so the script refuses a working tree with changes or a commit that isn't pushed: the download has to be the code its tag points at.
2. Pick the next version, as `1.2.3` or `1.2.3-beta`. The tag is the same with a `v` in front.
3. From the repository's root, run:

```
.\release\release.ps1 0.1.0
```

The download is then on the repository's Releases page: https://github.com/RomajiQuadhash/EpsilonCombatEngine/releases

If the repository is private, only people with access to it can see the release. Send them the zip from `publish/` in that case.

## What the script does

In order, stopping at the first thing that is wrong:

1. Checks that the working tree is clean and that the current commit is on GitHub.
2. Checks that the version isn't a tag already.
3. Runs every `*-Test` project, one at a time, since `dotnet test` doesn't work here.
4. Publishes TestMachine self-contained, as one exe with `fight.json`, `scenario/` and `tuning/` next to it.
5. Zips it into `publish/`, which git ignores.
6. Makes the GitHub release on that commit, which makes the tag, and attaches the zip.

It never commits and never pushes a branch. The only thing it adds to GitHub is the tag and its release. If it stops before step 6, nothing has gone to GitHub and it can be run again with the same version.

## Switches

- `-DryRun` builds and zips, and sends nothing to GitHub. A tree that isn't clean or isn't pushed is then a warning and not a stop. Use it to try the download before releasing it.
- `-Draft` makes the release as a draft, which only you can see until you publish it on GitHub.
- `-Notes "..."` is the text of the release. Left out, GitHub writes it from the commits since the last release.
- `-SkipTests` doesn't run the tests. For a second try right after they passed.
- `-Runtimes win-x64,linux-x64,osx-arm64` builds for more systems, one zip each. Left out, it is `win-x64` only.

A version with a dash in it, like `0.2.0-beta`, is marked as a pre-release on GitHub.

## Checking a download

Run the dry run, then unpack the zip somewhere outside the repository and play from there:

```
.\release\release.ps1 0.1.0 -DryRun
```

Outside the repository matters: run from inside it, the program finds the repository's own `scenario/` folder first, and a zip that was missing its scenarios would still look fine.

## Known limits

- This folder is in git only because `.gitignore` names it as an exception. Folders called `Release` are otherwise ignored as build results, so a `release` folder anywhere else would not be committed.
- Only `win-x64` has been tried.
- A zip made on Windows doesn't keep the "executable" mark that Linux and macOS want, so whoever unpacks one of those has to run `chmod +x TestMachine` once.
- A release can be deleted on GitHub, but someone may have downloaded it already. For a mistake, release the next version and don't reuse the number.
