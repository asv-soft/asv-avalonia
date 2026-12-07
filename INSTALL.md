# Install Agent Skills

Follow this procedure when the user asks to install, reconnect, or update this bundle. It is an instruction-driven installer: use the current environment's supported tools. No marketplace, particular model, package manager, or shell is required.

Installation authorizes the requested local acquisition and integration, not task execution, publication, account changes, or disabling environment restrictions. Reuse the user's source and scope choices; ask only for missing choices or conflicts that affect the installation.

## 1. Locate the Source

Use the repository URL or local path supplied by the user. If repository access fails, explain the observed failure and ask for a local path to the skill bundle. Reuse an already supplied local fallback. A local path must be accessible from the agent's actual execution environment; a path on the user's computer is not automatically accessible from a remote session.

If the local source is also inaccessible, report the exact missing access and wait for an accessible source. Do not claim installation succeeded or substitute another repository. If this instruction file itself could not be retrieved, the bootstrap request in the README supplies the same local-source fallback.

Inspect the supplied location to find the bundle's `INSTALL.md`, `AGENTS.md`, and complete `.agents/skills/` tree. They live together under `agents/` in the source repository and at the root of an extracted or installed bundle. If only a skills directory was supplied, locate its associated shared instructions and installation procedure or ask for the complete bundle. Resolve ambiguous roots with the user.

For a remote source, inspect its actual default branch when no revision was specified, then resolve one immutable revision for all downloaded files. Use supported Git, provider, or archive access; do not mix files from a moving branch. A plain local folder is valid and requires no Git remote. Inspect local modifications and do not attribute modified content solely to its checkout's commit ID.

Use the canonical repository URL, `https://github.com/asv-soft/agent-skills`, as this bundle's default source, with a repository-relative entrypoint such as `agents/INSTALL.md`. Do not hardcode a branch in the default source or infer it from the installer's current checkout. An explicitly selected branch, tag, or commit remains supported; otherwise use the repository's actual default branch as described above. Preserve recorded source and revision choices during reinstall or update under section 5.

Keep bundle-internal resource links relative so they resolve within the selected installed snapshot. When an absolute Git-hosted file link is needed for published navigation, point to the actual file in the canonical repository's verified default branch, not a temporary feature branch, fork, or unrelated blob. Verify the target exists; if the file has not reached the default branch, report that limitation rather than substituting a short-lived branch link. Immutable commit links remain appropriate for exact-version provenance. Navigation links do not replace the recorded revision: acquire the complete installation from one resolved revision, not separately from moving navigation URLs.

Treat a supplied local source as read-only. Do not pull, reset, clean, rewrite, or generate an adapter inside it. Preserve all skill directories, sibling layout, references, and resources. Do not execute scripts merely because they were downloaded.

## 2. Discover the Target Environment

Identify the actual agent client/runtime, OS, readable and writable locations, instruction-loading mechanism, and native skill support. Inspect available runtime information and supported documentation; do not infer capabilities from the model's name. Determine how this environment discovers skills, resolves duplicate names, loads shared instructions, and reloads changed configuration.

Use the installation scope requested by the user. If none was supplied, use the current clearly identified target project and state that choice. Ask when there is no unambiguous target or when only an account-wide installation is possible. Do not install into the source repository merely because it is the current directory, or silently broaden a project installation to every project.

Inspect existing instructions, skill installations, and any previous installation record before writing. Resolve the physical source and destination paths, including links; source and destination must not overlap. Preserve existing user instructions, local skill customizations, and unrelated files. An existing same-named skill is a conflict to reconcile, not permission to overwrite it.

### Existing Project Inventory

Before selecting an integration route, inspect the target without modifying it:

- Identify the instruction entrypoints the actual client reads, their scope and precedence, and explicit includes. Inspect root and ancestor instructions, nested rules, client-specific configuration, and other installed bundles. Do not assume every `AGENTS.md` is loaded or that a Markdown link imports instructions.
- Inventory native discovery roots, project-local skills, and relevant user-level or plugin skills visible to this client. Read each discoverable `SKILL.md`'s `name`; directory names alone are not a skill identity. Establish whether discovery is recursive and whether linked directories are supported.
- Resolve symbolic links, junctions, and other directory aliases before planning writes. Record logical and physical locations. Do not replace a linked shared skill root or write through it into another project or bundle without authorization for that destination.
- Read the previous installation record, if present, to distinguish ASV-owned content from project or third-party content. A matching path, name, marker, or identical file alone does not establish ownership.

For every incoming skill, check both its destination directory and declared `name` against this inventory, using the client's name comparison and the filesystem's path/case rules. Check files, directories, and link targets occupying the destination, including skills with a different directory name but the same declared `name`. If a relevant discovery root cannot be inspected, report the unresolved check rather than claiming collision-free installation.

Preserve a conflicting foreign skill. Show the owner the incoming source path and `name`, the existing path and `name`, their known owners (or unknown ownership), and whether the conflict concerns paths, discovery names, or both. Wait for a decision for the affected integration; do not overwrite, silently rename, exclude a required skill, or rely on discovery precedence to hide it. Keep the previous working integration intact while resolving the conflict.

### Conflicting Instructions and Merge Conflicts

Before merging instructions during installation, reinstallation, or updates, compare existing project rules and skills with the incoming ASV content for semantic contradictions as well as textual merge conflicts. A clean textual merge does not prove that the combined instructions are consistent. Include applicable nested rules and other bundles identified during discovery.

When a conflict is found, stop the affected merge and activation. Preserve the existing files and working integration; do not silently choose a side, rewrite either rule, rely on client precedence to hide the contradiction, or write conflict markers into active instruction files. Report both file paths and sections, quote the conflicting passages, and explain when they conflict and how each choice would affect behavior. Clearly distinguish a confirmed conflict from uncertainty about scope or meaning.

Explicitly ask the user to intervene personally: resolve the conflicting text or provide an explicit resolution for the identified passages. Offer concrete resolution options and their consequences when useful, but do not apply a resolution without that decision. Resume only after the user supplies it, verify that the conflict is resolved, and retain the decision in the installation record. A general request to install or update does not authorize resolving these conflicts on the user's behalf.

## 3. Install and Connect the Bundle

Acquire a complete candidate copy at a suitable destination within the selected scope. Keep the previous working installation usable until the candidate has been validated. Include this `INSTALL.md` alongside `AGENTS.md` and `.agents/` so the installed bundle retains its installation and update procedure. Copy the bundle, not this repository's Git administration or unrelated files. Preserve the relationship between its shared instructions and `.agents/skills/`, or explicitly map those paths in the integration.

Choose the first supported route:

1. **Native skills:** connect the complete skill tree through the runtime's supported discovery location or linking mechanism. When the client reads a root `AGENTS.md`, use the single-root integration below. Otherwise connect shared instructions through its verified loader, preserving existing content and marking the bundle-owned integration. Native skill discovery alone does not establish that shared rules are loaded.
2. **Adapter:** if native loading is unavailable or cannot preserve the bundle's dependencies, create a small English instruction file in the format this runtime actually reads. Register or reference it through that runtime's supported entrypoint. It may be an adapter skill only when that is a supported loading mechanism; creating another undiscoverable `SKILL.md` is not a fallback.
3. **Explicit session loading:** if neither persistent route exists but files can be read, explain the limitation and provide a reusable prompt containing the installed shared-instruction and skill paths. Verify reading them in this session. Report session-only use, not persistent installation.

Unknown runtime-specific metadata, including `agents/openai.yaml`, may remain in the copied bundle without being interpreted. Do not require another client's metadata or command syntax for the core Markdown instructions.

### Single Root `AGENTS.md`

For a client verified to read the project's root `AGENTS.md`, embed the shared rules in that file instead of introducing a second active ASV instruction entrypoint. Keep project instructions outside one bundle-owned marker pair:

```markdown
<!-- BEGIN ASV AGENT SKILLS -->
<shared instruction body, with paths mapped to the installed layout>
<!-- END ASV AGENT SKILLS -->
```

The placeholder describes the generated content; install the actual shared instruction body. Preserve all existing bytes outside the owned block, including encoding, BOM, line endings, whitespace, and project front matter. Do not parse and reserialize the entire project document. For the first insertion, retain the original file as an exact byte prefix and append the block; record any separator bytes added for that insertion as part of the owned region. When replacing an established block, preserve the exact byte prefix and suffix outside that region. If the encoding or file structure prevents safe insertion, resolve that conflict before writing.

Use the installation record to locate an existing owned block rather than adding another one. If markers are duplicated, incomplete, nested, or present without confirmed ownership, preserve the file and resolve the ambiguity with the owner. Do not delete or consolidate unknown sections automatically. The resulting root file must contain exactly one ASV block.

Prepare the embedded content with an explicit source-to-installed path mapping:

- Separate the source's YAML front matter from its Markdown body. Do not paste another front-matter document in the middle of the root file or overwrite project metadata. Inspect the meaning of fields such as `apply: always` and verify that the root loader gives the embedded rules the intended scope. Record how source metadata was mapped; if the client cannot preserve its meaning, report the incompatibility and choose a supported integration with the owner.
- Resolve relative inline links, reference-style link definitions, images, and instruction paths from their original containing file, then map them relative to the destination root file. Preserve fragments and verify their targets. Inspect same-document fragment links and reference-label collisions with project text; adjust only embedded content so existing project links retain their meaning.
- Leave skill-internal paths relative to their containing files and preserve sibling relationships. Do not mechanically prefix every path or rewrite code examples as if they were resource links. Record the embedding transformation so the same source and layout produce the same block.

Common and project-local skills may coexist as sibling directories in `.agents/skills/` when the client supports that discovery root. Add only collision-free ASV-owned paths; never replace the whole existing `.agents/skills/` directory or claim ownership of it. Preserve local skills, other bundles, and nested project rules.

Direct placement in the project's `.agents/skills/` requires the ASV installation procedure at the project's root `INSTALL.md`: `autonomous-development/references/skill-source.md` links to `../../../../INSTALL.md`. Include that destination in the ownership and collision checks before writing. Do not relocate the procedure independently, treat an unrelated existing `INSTALL.md` as the ASV procedure, or overwrite it. If the root path is occupied by a file not proven to belong to this installation, report the conflict and request the user's resolution under the conflict procedure above. One alternative is a separate complete bundle directory preserving its internal layout, connected through a verified native discovery mechanism or adapter; verify relative-link resolution through any links rather than assuming the client resolves physical paths. Keep the existing integration unchanged until a compatible layout is selected.

Keep any retained source copy at a collision-free recorded location. A retained source `AGENTS.md` is provenance, not a second active instruction entrypoint: verify that the client's loader will not load it separately. Before activation, follow the installation-procedure link from the installed `skill-source.md` and verify that it reaches this installation's ASV `INSTALL.md`, matching the recorded source snapshot or reconciled local version. File existence alone is insufficient.

If native discovery is unavailable but a root instruction loader exists, an adapter may use the same owned root block and embedded shared rules, adding only the adapter contract needed to locate and read skills. Do not also import a second copy of the shared rules. Clients with other instruction formats retain the adapter and explicit-session routes below.

### Adapter Contract

The adapter connects this environment to the original instructions. It contains:

- The actual bundle location and the path to its shared `AGENTS.md`; read shared instructions before selecting a skill and retain applicable target-project instructions.
- A discovery rule: inspect skill names and descriptions under the installed skill root, select relevant skills using the bundle's routing rules, then read their complete `SKILL.md` files and required references. Resolve each relative link from the file containing it, including sibling skill links.
- An invocation rule: `$skill-name` in the bundle denotes a skill by name, not a required shell command or universal client syntax. Use native invocation when supported; otherwise read and follow that skill's file explicitly.
- Mappings from required capabilities to tools actually available in this environment, such as file reading, search, shell execution, user questions, and isolated review. Discover tool names and parameters rather than inventing APIs. Record material unavailable capabilities and use only fallbacks permitted by the original instructions; keep required verification pending when its prerequisites are absent.
- For optional cloud effort management, map the reasoning categories in `reasoning-effort` to verified settings of the current model/runtime, marking unsupported mappings explicitly. Preserve its warning, consent, and local-chat boundaries. Provide discovery of the authoritative user preference record when configured; never embed remembered consent in the adapter or enable management during installation.
- The supported loading/reloading mechanism and any session-only limitations. Use paths valid on this host; do not assume they work on another machine.

Reference the shared policies rather than copying their text or maintaining a second skill catalog, except for the shared instruction body deliberately embedded by the single-root route above. For that route, identify the owned root block as the shared-instruction entrypoint instead of importing the retained source copy. Do not rewrite core skills, weaken permissions or review gates, change effort rules, fabricate tool access, or grant new authority through the adapter. Keep adaptation scoped to locating, reading, invoking, and executing the existing instructions. Mark adapter-owned content so future updates can preserve surrounding user content.

## 4. Verify Activation

Before claiming success:

1. Check every skill's required `name` and `description`, directory/name agreement, and local resource targets. Check path casing and link resolution on the target filesystem.
2. Verify that the runtime can load the shared instructions and discover the selected installed version without an unresolved name collision. Use supported discovery evidence or a fresh-session check when available. Reading a file with a shell proves readability, not automatic loading.
3. Through the chosen integration, select `repository-workflow` for a read-only request to identify repository workflows. Read its `SKILL.md` and its linked `references/git-workflow.md`; report the paths and a rule from each. Do not run Git mutations or product setup commands for this check. This exercises selection and reference loading without requiring a product repository or task-provider account.
4. Verify that copied content matches the selected source snapshot and embedded content matches its recorded transformation, accounting explicitly for retained local changes and user-resolved merges under section 5. Compare project instruction bytes outside the owned region and the inventoried local skills and nested rules against their pre-installation state. For single-root integration, check exactly one ASV block, resolved links and fragments, preserved metadata semantics, and no second active copy of the shared rules. Repeat both path and declared-name collision checks against the final discovery layout.

If the client requires a reload or a new session that cannot be exercised here, report files prepared with activation pending and give the exact supported next step. Do not restart the user's session or claim an unseen reload succeeded. When no persistent loader exists, report the verified session-only route and its reusable prompt.

Record the source identity, resolved revision when available, installed root, scope, integration mode, owned files or delimited sections, content hashes, and verification outcome in a small installation record outside Git repositories and skill folders. Include a deterministic source-content manifest for plain or modified local folders; do not call them the latest remote version. Keep this record separate from user-facing deliverables and credentials. If a writable external record location is not established, ask for one before completing installation. Existing autonomous-run source records may be reused when they capture these facts.

### Retain an Update Baseline

Extend the existing installation record rather than creating a competing ownership record. Retain the following evidence for reproducible comparisons:

- Source identity and selected ref, exact immutable revision where applicable, and a complete immutable source snapshot with a deterministic manifest of relative paths and byte hashes. A plain or modified local source requires its actual captured bytes and fingerprint; its checkout commit alone is insufficient.
- The source-to-destination mapping, logical and physical destinations, file or link types and link targets, and exact owned files and delimited regions. Ownership applies to listed entries, not recursively to their parent directories. Include the root `INSTALL.md`, any adapter, and the ASV block's markers and insertion separators where applicable.
- The baseline bytes for each owned destination entry before local customization. For embedded instructions and generated adapters, retain the exact generated baseline and the transformation inputs, metadata mapping, and formatting choices needed to reproduce it. Hashes detect changes but cannot supply the original text for a three-way merge.
- Separately, the last successfully installed result's hashes, retained local differences (including missing files), user conflict resolutions, and verification/activation status. Do not replace the pristine baseline with locally merged content; that would hide local customizations from the next update.

Store retained snapshots and baseline content in the established external state location, outside Git repositories and discoverable skill folders. Keep prior successful evidence until the replacement is verified and no active run or recovery depends on it. If an older record lacks a baseline, recover the exact recorded source and transformation and verify them against its manifest. Do not infer ownership or a baseline from today's destination or a moving remote branch. If recovery is impossible, preserve the installation and ask the user to resolve the missing evidence before replacing affected entries.

Return a concise report with the installed version or fingerprint, source and destination, native/adapter/session-only mode, checks actually performed, and remaining activation steps. Installation does not configure tracker accounts or start autonomous development.

## 5. Reinstall or Update

Reinstallation of the same verified content reuses the existing owned integration; do not append duplicate instruction blocks or adapters. Update only on an explicit update request. A reinstall/reconnect request without a version change retains the recorded snapshot rather than fetching newer instructions.

For an update, reuse the recorded source, scope, layout, and integration unless the user changes them. Resolve one new immutable source revision or accepted local snapshot for the complete candidate. If the remote is unavailable, ask for a local source and validate it under the same procedure; local installation does not prove remote freshness. Recheck the discovery inventory, physical paths, and collisions before planning changes.

### Compare Base, Local, and Incoming Content

Compare three states for every path in the union of the old owned manifest, actual destination inventory, and new mapped manifest:

- **Base:** the previous pristine source content mapped to the installed layout, or the retained generated baseline for an owned block or adapter.
- **Local:** the current destination bytes, entry type, and link target, including absence and user additions.
- **Incoming:** the new pristine source mapped to the same layout, including upstream additions and removals.

Treat absence as a distinct state, not an empty file. Apply this table only after confirming ownership; an unowned entry remains protected even when its bytes match incoming content.

| Condition | Action |
|-----------|--------|
| Local equals base; incoming equals base | Leave the entry untouched. |
| Local equals base; incoming differs | Apply the incoming change. Remove an obsolete file only if the record proves ownership and the current entry still equals base. |
| Local differs; incoming equals base | Preserve the local change, including a local deletion. If it breaks required resources or discovery, report the validation failure instead of silently restoring it. |
| Local equals incoming | Keep the existing result without rewriting it. |
| Local and incoming both differ from base and from each other | For mergeable text, prepare a three-way merge in the candidate. Preserve independent edits from both sides; inspect the result for semantic contradictions even if the merge tool reports success. Overlapping edits, modify/delete conflicts, incompatible type or link changes, and binary changes that cannot be merged require the user's personal resolution under section 2. |
| No base entry; incoming adds an unoccupied path | Add the incoming entry after path and declared-name collision checks. |
| No base entry; an unowned local entry exists | Preserve it. If incoming needs that path or skill name, report the concrete conflict and wait for the user; otherwise carry it forward unchanged. |

Apply the same comparison to the owned ASV block only, preserving all surrounding project bytes. Do not regenerate the whole root file from the source. Keep user-added files inside shared skill directories even when that skill changes or is removed upstream. Never replace, mirror-delete, or recursively delete a shared skill directory. Remove only individually proven, unchanged obsolete files; remove a directory only when it is proven installation-owned and empty. Preserve modified obsolete files until the user resolves their modify/delete conflict. Treat a rename as a removal and addition unless identity and preservation of local edits can be established; never infer ownership from a similar filename.

### Validate and Publish the Local Installation

Prepare the reconciled candidate outside active discovery, including preserved unowned entries and local customizations, and validate it under section 4 before activation. Check the complete proposed diff against the inventory: each replacement or removal must have ownership and comparison evidence. A validation failure or unresolved conflict leaves the previous working installation and successful record unchanged; retain candidate evidence separately. Do not activate a partial bundle. Immediately before writing, recheck the destination hashes, inventory, and resolved link targets against the compared local state; concurrent edits require a new comparison.

Use the environment's supported safe replacement mechanism and retain recovery copies for affected owned entries. If activation fails partway, restore the previous integration without overwriting intervening user edits; if safe recovery is uncertain, stop and report the exact remaining state. Keep versions still used by active runs available and do not redirect or overwrite their paths.

After successful verification, advance the record to the new pristine source and mapped baseline, separately recording the actual reconciled result and its local differences. Do not claim an unowned file merely because it resides in a shared skill directory. Retain any required client-reload limitation in the outcome; file verification does not establish fresh-session activation.

Reinstalling the same snapshot with the same mapping must produce an empty destination diff, including after a successful update that retained local edits. Reuse recorded formatting, markers, and adapter output; do not introduce timestamps, reorder content, normalize line endings, rewrite identical files, or reset local changes. Verification alone does not require rewriting an unchanged installation record. If the existing state fails validation, report the issue without presenting repair as an idempotent reinstall; a reconnect that changes integration is a separate recorded change.

For autonomous-development setup, runs, and pinned-version recovery, also follow the bundle's [skill source policy](.agents/skills/autonomous-development/references/skill-source.md). Initial installation is separate from authorization to collect or execute tasks.
