# Releasing ElasticLM

This is the owner's guide to the release path of design §20.5 (decision 0.109) and the threats it holds against (§5.3
T22–T25, and T28 for the documentation site of §20.7). `.github/workflows/release.yml` builds, checks, and attests every release; nothing is published without the
owner's approval. The first release, the prerelease `v1.0.0-rc.1` (roadmap rows V1e0a and V1e0b), was published on
2026-11-29 at 05:22Z (UTC). It is immutable: its notes and files cannot change.

## One-time setup

Do these once. Each step closes a gap the threat model names. Step 5, nuget.org, and the documentation site are used
only by a version without a suffix (V1e): an rc pushes no package and publishes no site.

The others were done before the first tag, `v1.0.0-rc.1`. While `release.yml` is on `main`, a `v*` tag must not start the `publish` job without the
owner's approval, so the owner set the environment `release` and the tag rulesets before V1e (roadmap row V1d20,
Issue #339). The owner then turned on immutable releases as well, so that a release published before V1e cannot
change either. Read with `gh api` on 2026-11-28 between 11:14Z and 11:45Z (UTC):

| Step | State |
| --- | --- |
| Repository, steps 1 to 4 | Done. The owner is the only collaborator, the default workflow permissions are `read`, both tag rulesets are active, and immutable releases are on |
| Environment `release` | Done. It has no secrets and no variables |
| Repository, step 5 (`NUGET_USER`) | In V1e |
| Repository, step 6 (the tokens) | Read by the owner on GitHub's pages on 2026-11-28: no personal access token, and GitHub CLI as the only authorized OAuth app |
| nuget.org | In V1e |
| Documentation site (Pages, environment `github-pages`) | In V1e |

### Repository

1. Keep write access to the owner alone: add no collaborators (T22). Anyone with write access could push a tag.
2. Settings → Actions → General → Workflow permissions: **Read repository contents and packages permissions**. Each job of
   `release.yml` asks for what it needs.
3. Settings → Rules → Rulesets → New tag ruleset, twice. Both target tags matching `v*` and are **Active**:
   - `release`: **Restrict updates**, **Restrict deletions**, and **Block force pushes**. Bypass list: empty. While
     this ruleset is active, no push or deletion moves or removes a `v*` tag, not even the owner's; a failed release
     gets the next version.
   - `release-create`: **Restrict creations** and **Block force pushes**. Bypass list: **Repository admin**, mode
     **Always**. Only a repository admin, and so only the owner (step 1), can create a `v*` tag; the workflows'
     `GITHUB_TOKEN` cannot.

   One ruleset cannot do both. The page on the rules
   (https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/available-rules-for-rulesets)
   says of **Restrict creations**: "If selected, only users with bypass permissions can create branches or tags whose
   name matches the pattern you specify." So a ruleset with an empty bypass list lets nobody create a tag, and a ruleset whose bypass list names the owner lets
   the owner move and remove tags too. With two rulesets, "the rules in each of these rulesets are aggregated", and a
   ruleset can "allow certain users to bypass the rules in the ruleset"
   (https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets).
   The page does not say that a bypass leaves the rules of another ruleset in force. What shows it is the reading of
   `current_user_can_bypass` with `gh api`: `always` for `release-create` and `never` for `release`. Moving or removing
   a tag as the owner has not been tried: the only `v*` tag, `v1.0.0-rc.1`, is the tag of a published release, and
   pushing a tag starts `release.yml`.

   The rulesets do not hold against the owner's own account. "You can edit, monitor, and delete existing rulesets in a
   repository"
   (https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/managing-rulesets-for-a-repository),
   so the owner, as the repository admin, can change or delete either ruleset and then move the tag (read there, not
   tried). Anything that holds the owner's credentials can create a `v*` tag, including the owner's `gh`
   login and any agent that uses it. Publishing still waits for the approval of the environment `release`, but the
   owner is its required reviewer, so the owner's token can give that approval through the REST API too, and the same
   token can change the environment's rules
   (https://docs.github.com/en/rest/actions/workflow-runs, https://docs.github.com/en/rest/deployments/environments).
   The same holds for the environment `github-pages`. See design §5.3 T22, and §5.4 for the owner's account.
4. Turn on **Immutable releases** in the repository settings
   (https://docs.github.com/en/code-security/concepts/supply-chain-security/immutable-releases). A published release's tag
   and files cannot change, even for the owner; a draft still can (T24).
5. Settings → Secrets and variables → Actions → Variables: add `NUGET_USER` with the owner's nuget.org profile name. It is
   not a secret; `NuGet/login` sends it with the OIDC token.
6. Check, by reading only, that the GitHub CLI token is the only GitHub credential with the `repo` scope (design T28
   and §5.4). Change no setting of the machine and no other repository.
   1. Settings (of your account) → Developer settings → Personal access tokens → **Tokens (classic)** and
      **Fine-grained tokens**: note each token and its scopes. No token other than GitHub CLI's may have `repo`.
   2. Settings (of your account) → Applications → **Authorized OAuth Apps**: note the apps.
   3. Write what you saw on Issue #340, or tell the agent, who writes it there and in `docs/rows/V1d21.md`. If a token
      with `repo` is there, design §5.4 gets it in the row of the owner's account.

   On 2026-11-28 the owner saw no personal access token of either kind, and GitHub CLI as the only authorized OAuth
   app.

The `main` ruleset requires no status checks, and **Allow auto-merge** stays off: the owner decided so on 2026-11-28
(design §20.5, "`main` の検査とマージ"; Issue #340). GitHub does not stop the merge of a pull request whose checks
are red or still running.

### Environment `release`

Settings → Environments → New environment `release`:

- Required reviewers: the owner.
- **Prevent self-review**: off. The owner is the only reviewer and also pushes the tag; with it on, nobody could approve.
  (https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments)
- **Allow administrators to bypass configured protection rules**: off.
- Deployment branches and tags: **Selected branches and tags**, with the tag rule `v*` only.
- No environment secrets. Publishing to NuGet needs none.

### nuget.org

1. Turn on two-factor authentication for the nuget.org account, and the GitHub account too (a passkey where possible).
2. Create no API key. Delete any that exist. Put no NuGet secret in GitHub (T23).
3. Account → Trusted Publishing → add a policy (https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing):
   - Repository owner `YUKIKEDA`, repository `ElasticLM`, workflow file `release.yml`, environment `release`.
   - Packages: `ElasticLM.*`.
   - The first version without a suffix creates the two packages (an rc pushes none), so the policy needs the scope that
     allows new packages. After that release, narrow it to new versions of existing packages.
4. In V1e, before the pull request that switches the user documentation to nuget.org, decide whether to reserve the ID
   prefix `ElasticLM.` or to publish first and so take the names
   (https://learn.microsoft.com/en-us/nuget/nuget-org/id-prefix-reservation).

### Documentation site (GitHub Pages)

The `pages` job of `release.yml` publishes the user documentation to `https://yukikeda.github.io/ElasticLM/` after the
release is published (design §20.7, T28).

1. Settings → Pages → Build and deployment → Source: **GitHub Actions**
   (https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site).
   Never switch it back to "Deploy from a branch": a branch source publishes on a push, without the workflow and its
   checks.
2. Settings → Environments → `github-pages` (GitHub creates it with the Pages source; create it if it is missing):
   - Required reviewers: the owner. **Prevent self-review**: off.
   - **Allow administrators to bypass configured protection rules**: off.
   - Deployment branches and tags: **Selected branches and tags**, with the tag rule `v*` only. Remove any rule GitHub
     added (it may allow only the default branch, which would refuse a tag's run).
   - No environment secrets.
3. Check the settings:
   - `gh api repos/YUKIKEDA/ElasticLM/pages --jq .build_type` prints `workflow`.
   - `gh api repos/YUKIKEDA/ElasticLM/environments/github-pages` shows the owner as the required reviewer and
     `can_admins_bypass` as `false`.
   - `gh api repos/YUKIKEDA/ElasticLM/environments/github-pages/deployment-branch-policies --jq '.branch_policies[] | [.type, .name]'`
     prints only `["tag","v*"]`.
   - Once the site is published, open it: GitHub serves `github.io` sites over HTTPS
     (https://docs.github.com/en/pages/getting-started-with-github-pages/securing-your-github-pages-site-with-https).
4. Do not create a repository named `yukikeda.github.io`. A user site there would share the documentation's origin and
   could take over its pages with a service worker (design §5.4).

## Cutting a release

1. Open a pull request that sets `VersionPrefix` in `Directory.Build.props` and adds a `CHANGELOG.md` section for the
   version, `## [<version>] - <date>`. A prerelease tag (`v1.0.0-rc.1`) needs its own section (`## [1.0.0-rc.1]`).
   Merge it.
2. Check the container images pinned in `release.yml` (`ALMALINUX_IMAGE`, `ALPINE_SDK_IMAGE`, `BUILDKIT_IMAGE`):
   Dependabot does not update a digest in a workflow's `env`. Take the current digest of `almalinux:8`, of
   `mcr.microsoft.com/dotnet/sdk:<DOTNET_SDK_VERSION>-alpine3.24-aot`, and of the latest `moby/buildkit` release (for
   example with `docker buildx imagetools inspect <image>`), and update them in a pull request if they changed. Raising
   `DOTNET_SDK_VERSION` always changes the Alpine image's tag and digest. The base of the `elm-service` image, in
   `eng/container/Dockerfile`, is raised by Dependabot's pull requests; merge the open one before the release.
3. Release a candidate first: the owner tags the merge commit on `main` with `v<version>-rc.<n>` (`v1.0.0-rc.1`, then
   `v1.0.0-rc.2`) and pushes the tag. No tag is pushed before [the check before a tag](#the-check-before-a-tag) is done
   and the owner has read its result. Before the tag, also check that the date of the version's `CHANGELOG.md` section is the day of the tag, and correct it in a
   pull request if not: `release.yml` reads the section but not its date. An
   rc tag (a version with a suffix) publishes only a GitHub prerelease, after the same approval of the environment
   `release` (step 6): the `publish` job pushes nothing to nuget.org or GHCR and attests no image, and the `pages` job
   does not run, so the documentation site is not published (design §20.5, "V1e で変えること"; roadmap row V1e0a).
   The prerelease's page on GitHub holds every file of the draft and GitHub's source archives of the tag; users of
   the prerelease read the documentation in `elasticlm-docs-<version>.zip`, a copy of the site that opens from disk.
   The tagged commit must be a merge commit on `main` whose push ran `ci.yml`, and that run must have passed: the
   `ci-passed` job looks for a successful `ci.yml` run for a push to `main` at the tagged commit, and `attest`, `draft`,
   `publish`, and `pages` wait for it (design §20.5, "出荷のゲート"). A commit of a pull request's branch has no such run,
   even when `main` reaches it. Push the tag after that run has passed (`gh run list --workflow ci.yml --branch main
   --event push --commit <sha>`). The job does not wait: if the run is still going, failed, or was cancelled, the job
   fails with the run's URL, and also when the tag came so soon after the merge that the push run does not exist yet.
   Re-run CI if it failed (`gh run rerun <CI run ID> --failed`; a cancelled run, or one that ended in another way,
   with `gh run rerun <CI run ID>`), and once it passes, `gh run rerun <release run ID> --failed`. The build and check jobs
   do not wait for `ci-passed`, so they have already run.
4. `release.yml` checks that the tag is `VersionPrefix` (or `VersionPrefix-<suffix>`), that the commit is on `main`, and
   that `CHANGELOG.md` has the section. It builds the seven runtime identifiers, the packages, and the documentation
   zip, checks them, writes `SHA256SUMS`, attests every file, and creates a **draft** GitHub Release. A job that takes
   files from another job checks them against the SHA-256 lines that job gave as its output, and that there are no
   other files; a job whose check fails stops the run before the draft. One download is not checked this way: the
   site's artifact, which the `pages` job deploys (design §20.5, "ジョブの間の artifact の確かめ"; §5.4).
5. Open the draft. Check the files, the notes, and the job summaries (sizes, runtime dependencies, glibc version). Each
   `libelasticlm-<version>-<rid>` archive holds the library, `elasticlm.h`, and `LICENSE` at its top; on `win-*` it also
   holds the import library `elasticlm.lib`, which stays out of the `-symbols` archive (decision 0.118). The build job
   has checked that the two `win-*` zips hold exactly these files and `elasticlm.pdb`.
   `elasticlm-docs-<version>.zip` holds the documentation site built to open from disk (`file://`): `index.html` at
   its top is the English site, and `ja/index.html` the Japanese one. It has no search. The `site` job has checked that
   both files are in it (design §20.5, "配布物"; Issue #561).
6. Approve the `release` environment in the run. The `publish` job downloads every file of the draft and checks it
   before it pushes anything: `SHA256SUMS` against the `checksums` job's hash of it, every file against `SHA256SUMS`,
   and that the draft holds exactly the files `SHA256SUMS` lists and `SHA256SUMS` itself. It checks the image tar
   against the `image` job's hash too. Then, for a version without a suffix, it pushes the `.nupkg` and `.snupkg` to nuget.org and the image to GHCR; for an rc it skips both and the image attestation.
   Right before it publishes the release, it reads the draft's files again and compares each name and GitHub's SHA-256
   of each file with the checked lines (design §20.5, "公開のジョブの確かめ"). Do not add or replace a file of the draft:
   the job stops on any file `SHA256SUMS` does not list, and if it stops at the last check of a version without a
   suffix, the packages and the image are already pushed. Do not edit the draft's notes, title, or prerelease setting either: the job publishes them as
   they are, unchecked. An rc's draft is marked as a prerelease by the `draft` job, and publishing keeps the mark: the
   job runs `gh release edit <tag> --draft=false`, which does not send the prerelease field.
7. If the push succeeds and publishing the release fails, re-run the `publish` job: the push skips versions that exist.
8. For a version without a suffix, after `publish`, approve the `github-pages` environment in the same run. The `pages` job deploys the site the `site` job
   built from the tag. The site's artifact is kept for 7 days: approve both environments within that time. If the `pages` job fails because the artifact expired, re-run the `site` job of the same run: `gh run rerun <run ID> --job <site job ID>` (the job IDs are in `gh run view <run ID> --json jobs`). GitHub runs `site` again from the same tag, then `pages`, which needs the approval again; the jobs `site` does not depend on, `publish` among them, are not run again. A run can be re-run for up to 30 days. The tag's run does not run `pnpm audit`, so an advisory published since the tag does not stop it.
9. When the candidate is good, tag `v<version>` the same way, after the same check. Until roadmap row A-6, each tag's
   site replaces the one before it; that row comes before any tag after `v1.0.0`.

A run that fails before the draft leaves nothing behind. Fix the cause on `main` and release the next version: a tag is
never moved.

### The check before a tag

A published release cannot be changed (immutable releases, step 4 of the repository setup). Its notes are the
version's `CHANGELOG.md` section, which `release.yml` copies as it is, and its documentation is the zip built from the
tagged commit. So both are checked before the owner gives the tag, on the `main` commit that will be tagged. The owner
ordered it on 2026-11-29, after `v1.0.0-rc.1`: no page that is wrong, stale, or hard to read is released, since a
release cannot be changed (Issue #580).

1. Reviewers read every page of `docs/guide/` and `docs/guide.ja/`, and `README.md` and `README.ja.md`, section by
   section, with no sampling, split by page kind among the reviewers. For `v1.0.0-rc.2` four reviewers took the
   first half of the reference pages, the second half, the explanation pages with the entry page, and the tutorials
   with the how-to guides. Each fact (a value, a limit, a default, an error code, a flag, a path, the
   order of steps, a figure) is read against `src/` and the design. Stale status text, broken links, a difference
   between English and Japanese, and a paragraph that packs several points are findings too. The findings go on an
   Issue, and each is fixed in a pull request or answered there with a reason (Issue #580, PR #581). So are the
   findings of the owner's review of that pull request.
2. Build the documentation zip as the `site` job of `release.yml` builds it. In `website/`, after
   `corepack pnpm install --frozen-lockfile`, with `ELASTICLM_SITE_FOR_FILES=1` set:

   ```powershell
   corepack pnpm exec docusaurus build --locale en --out-dir <folder>
   corepack pnpm exec docusaurus build --locale ja --out-dir <folder>/ja
   ```

   Zip the folder, then extract the zip into a new, empty folder.
3. Open every page of the extracted copy from disk (`file://`), English and Japanese. Each page has its `h1`, and the
   number of drawn diagrams (an `svg` with `aria-roledescription`, which Mermaid sets) equals the number of `mermaid`
   blocks in its source page. The site job's `check-mermaid.mjs` opens the site that GitHub Pages serves, over HTTP,
   not this copy. For PR #581 headless Microsoft Edge opened all 92 pages (46 in each language) this way.
4. The owner reads the documentation and the version's `CHANGELOG.md` section. The section lists every change a user
   of the release would notice since the last tag (`git log --merges <last tag>..origin/main`, and the body of each
   pull request), each item one point. For `v1.0.0-rc.2` the section first named only the documentation zip, and
   Issue #582 added the documentation changes of PRs #564 to #581 before the tag.
5. Only then does the owner give the tag (step 3).

## The container image

The `publish` job of a version without a suffix pushes the `elm-service` image to `ghcr.io/yukikeda/elm-service` (design §20.6); an rc pushes none. A package that is
published for the first time is private.

1. After the first version without a suffix pushes it, open the package's settings on GitHub and make it public. This cannot be undone
   (https://docs.github.com/en/packages/learn-github-packages/configuring-a-packages-access-control-and-visibility).
2. In the same settings, give Actions access to this repository only.
3. Create no personal access token (classic) with `write:packages` or `delete:packages`: GitHub Packages accepts only
   classic tokens, and such a token could push or move a tag without the workflow (design §5.3 T26).

## What users can check

`SECURITY.md` tells users how to check what they download: the `SHA256SUMS`, the attestation with
`gh attestation verify`, and how macOS treats the binaries, which are not notarized.
