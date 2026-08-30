# Versioning conventions

RoTools follows [Semantic Versioning 2.0.0](https://semver.org): `MAJOR.MINOR.PATCH`,
with an optional dotted pre-release tag.

## When each number moves

| Change | Bump | Example |
|---|---|---|
| Rewrite, or anything that breaks compatibility with the previous install | **MAJOR** | 1.2.0 → **2.0.0** |
| A new feature, backwards compatible | **MINOR** | 1.0.0 → **1.1.0** |
| Bug fix or polish only | **PATCH** | 2.0.0 → **2.0.1** |

Where the current release sits: 2.0 is a **rewrite** — new language, new UI toolkit,
new settings file — so it took the major bump rather than the 1.3.0 a new tool alone
would have earned.

## Pre-releases

A build that is not yet trusted as stable carries a dotted pre-release tag:

```
2.0.0-beta.1      first beta of 2.0.0
2.0.0-beta.2      next beta
2.0.0-rc.1        release candidate
2.0.0             the stable release
```

Rules that keep this well-formed:

- The tag is separated with a **hyphen**, and its counter with a **dot**:
  `-beta.1`, never `-beta1`, `beta-1` or `.beta.1`.
- Counters start at **1** and only ever increase within the same core version.
- Fixing a beta bumps the pre-release counter, not the patch number:
  `2.0.0-beta.1` → `2.0.0-beta.2`. The patch number moves only after 2.0.0 ships.
- SemVer orders pre-releases *below* the release they precede, so
  `2.0.0-beta.1 < 2.0.0-beta.2 < 2.0.0-rc.1 < 2.0.0`. The in-app update check
  implements exactly this comparison, which is what lets a beta user be told about
  the stable release without being told about an older stable one.

## Where the version is written

Four places, and they must agree:

| File | Field | Value |
|---|---|---|
| `version.txt` | whole file | `2.0.0-beta.1` |
| `src/RoTools/RoTools.csproj` | `<InformationalVersion>` | `2.0.0-beta.1` |
| `src/RoTools/RoTools.csproj` | `<Version>` / `<AssemblyVersion>` / `<FileVersion>` | `2.0.0` |
| `CHANGELOG.md` | heading | `## [2.0.0-beta.1] - 2026-08-29` |

Windows assembly metadata is numeric-only, so the pre-release tag lives in
`InformationalVersion` — that is the one the app reads and displays, and the one the
`BETA` badge on the About page keys off.

`version.txt` at the repository root is what the in-app update check downloads, so it
is the single source of truth for "what is published".

## Release assets

The in-app updater finds its download by suffix, so every release must carry these
names (the build scripts and CI produce them):

| Asset | Used by |
|---|---|
| `RoTools-<version>-win-x64-setup.exe` | Windows updater, and humans |
| `RoTools-<version>-win-x64.exe` | Portable Windows users |
| `RoTools-<version>-macos-arm64.zip` | macOS updater, and portable users |
| `RoTools-<version>-macos-arm64.dmg` | macOS humans |
| `SHA256SUMS.txt` | **Required** — the updater will not install anything missing from it. |

## Branches and tags

| Branch | Holds |
|---|---|
| `beta` | Pre-release work. `2.0.0-beta.N` is developed and tagged here. |
| `main` | Stable releases. A beta is merged here when its pre-release tag is dropped. |

Tags are the version prefixed with `v`: `v2.0.0-beta.1`. CI treats any tag containing
a hyphen as a GitHub **pre-release**, so betas never appear as the latest stable
download — and a tag builds regardless of the branch it points at.
