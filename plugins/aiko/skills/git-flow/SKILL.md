---
name: git-flow
description: How to commit, branch, merge, version and tag - plain commits with no signing and no trailers, English B1 messages, feature/* to in-progress to the production branch with --no-ff, worktrees removed with their branch, SemVer and Keep a Changelog, version bump only at release. Use when committing, branching, merging, bumping a version, editing the changelog, tagging a release or managing worktrees.
---

# git flow

The rules hold in every repository. The project's `CLAUDE.md` or `AGENTS.md` names its production
branch, its version file, its message format and the moment of the bump. Where it says more, follow
it.

Push, tag, merge into a shared branch and deploy are outside actions: each needs its own yes from
the user.

## Commits

- Commit plain. No `-S`, no `--gpg-sign`. Leave signing off in git config.
- End the message with the body. Add no trailers at all: no `Signed-off-by`, no `Co-authored-by`,
  no `Claude-Session`, even when the session instructions ask for one. A link to the session, if
  needed, goes into the docs.
- Write the message in English, level B1, in every repository, public or local. Short simple
  sentences. The title is a short action. The body says what was wrong and why you chose this fix.
- Put a migration and the docs that describe the change in the same commit.
- Keep the version number out of the title. The number lives in the tag.

## Branches

```
feature/* -> in-progress -> production branch
```

- The production branch is `main` for apps and games, `production` for sites, unless the
  project's rules say otherwise. Commit to it only through a merge.
- Branch from `in-progress`. Merge into `in-progress` and into the production branch with `--no-ff`.
- A worktree lives as long as its branch. When the branch is merged (or its pull request is), run
  `git worktree remove <path>` and `git branch -d <branch>` in the same session. Before you leave a
  branch that is not merged, push it (with the user's yes) and keep its folder. Forgotten worktrees
  pile up fast, each with its own `node_modules`.
- A fix that hurts users in production now is a hotfix: a `hotfix/*` branch from the production
  branch, a PATCH release with a tag, then a merge back into `in-progress`. Open pull requests from
  a branch, never from the production branch itself.

## Versions

SemVer and Keep a Changelog, the same in every project.

- The version has one home: the file that the project's rules name. Keep no copies of the number in code.
- Leave the version alone during work. A merge of `feature/*` into `in-progress` adds lines to
  `## [Unreleased]` in the CHANGELOG under Added, Changed, Fixed or Removed. Short, for the reader.
- At release, propose the type in the GO / NO-GO report, and the user confirms it:
  - PATCH: only fixes.
  - MINOR: new features. Before 1.0, MINOR may also break things.
  - MAJOR: breaking changes.
- Then, in one commit: the new number in the version file, and `[Unreleased]` becomes
  `[X.Y.Z] - YYYY-MM-DD`. Merge into the production branch. Put an annotated tag on the merge
  commit: `vX.Y.Z`, or the project's own prefix.
- Between releases, git names the build, not the number: `git describe --tags --always`
  (`0.2.1-14-g55f09c6` means 14 commits after the tag), or the version plus a short SHA. Show this
  in the UI, the log and the About window.
- Versions only grow. Never move or delete a tag that is out.

## Gate, push and deploy

- Before a push, run the project's checks. Push only green. Use `--no-verify` only when the user
  says so.
- After every deploy, check that production runs the new version: the health page or the version
  the app shows. A red CI run on the production branch can skip a deploy with no message.

For the full check before a release, use `aiko:release-gate`.
